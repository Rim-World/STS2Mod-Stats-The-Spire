using CommunityStats.Config;
using CommunityStats.Patches;
using CommunityStats.Settings;
using CommunityStats.UI;
using CommunityStats.Util;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Saves;

namespace CommunityStats;

/// <summary>
/// Stats the Spire (Local Edition) mod entry point.
/// Initializes Harmony patches, loads user settings, and attaches UI panels
/// to the scene tree. No network — all data is local.
/// </summary>
[ModInitializerAttribute("Initialize")]
public static class CommunityStatsMod
{
    private static Harmony? _harmony;

    public static void Initialize()
    {
        Safe.Info($"Stats the Spire (Local) v{ModConfig.ModVersion} initializing...");

        // Load saved settings (feature toggles, etc.) from disk.
        ModConfig.LoadOverrides();

        // Register the RitsuLib settings page before the user can open it.
        RitsuSettingsPage.Register();

        // Ensure data directories exist. A read-only AppData must not prevent
        // the game from starting; individual writes report their own errors.
        if (!ModConfig.EnsureDirectories())
            Safe.Warn("[Startup] data directory unavailable; running without disk cache");

        // Default-on 90-day cleanup. It runs after SaveManager initializes
        // the profile so current_run.save can protect the active run.
        ContributionRetention.ScheduleStartupPrune();

        // Pre-warm the in-memory career-stats cache from disk so the very first
        // 百科大全 → 角色数据 page open shows data instantly. This reads only
        // our own cache file; it does not touch SaveManager.
        Safe.Run(() => Collection.RunHistoryAnalyzer.Instance.GetCached(null));

        // A full history load needs SaveManager.InitProfileId, which NGame calls
        // after mod initialization. Wait for it instead of triggering the
        // "InitProfileId must be called" warning and an empty failed snapshot.
        Safe.RunAsync(WarmHistoryAfterProfileAsync);

        // Load saved filter settings
        Safe.Run(() =>
        {
            ModConfig.CurrentFilter = FilterSettings.Load() ?? new FilterSettings();
        });

        // Apply Harmony patches — patch each class individually so one failure
        // doesn't prevent the rest from loading.
        _harmony = new Harmony("com.communitystats.sts2");
        var assembly = typeof(CommunityStatsMod).Assembly;
        foreach (var type in assembly.GetTypes())
        {
            try
            {
                var processor = _harmony.CreateClassProcessor(type);
                processor.Patch();
            }
            catch (Exception ex)
            {
                Safe.Warn($"[Harmony] Failed to patch {type.Name}: {ex}");
            }
        }

        // Apply manual hook context patches. Each block is isolated so one
        // failed target does not prevent the remaining attribution hooks,
        // metric hook, or hotkey installation.
        TryInstall("relic hooks", () => RelicHookContextPatcher.PatchAll(_harmony));
        TryInstall("power hooks", () => PowerHookContextPatcher.PatchAll(_harmony));
        TryInstall("hand-draw modifier hooks", () => HandDrawAutoPatcher.Attach(_harmony));
        TryInstall("orb turn-end", () => OrbPassivePatch.PatchOrbTurnEndTriggers(_harmony));
        TryInstall("orb evoke", () => OrbEvokePatch.PatchOrbEvokeMethods(_harmony));
        TryInstall("killing blow", () => KillingBlowPatcher.PatchAll(_harmony));
        TryInstall("damage guard", () => RealDamageGuardPatch.Patch(_harmony));
        TryInstall("card generation", () => CardGenerationOriginPatch.Patch(_harmony));
        TryInstall("fool content hooks", () => FoolContentPatch.PatchAll(_harmony));

        // Harmony is now installed. The intent cache model lookup can safely
        // run and can be retried from CombatLifecyclePatch if ModelDb is late.
        Safe.Run(() => Util.MonsterIntentMetadata.Initialize());
        PatchInventory.Log(_harmony);

        // Register ModManager.OnMetricsUpload hook for run contribution saving
        RunLifecyclePatch.RegisterMetricsHook();

        // Register hotkeys and attach UI panels to scene tree
        Safe.Run(() => RegisterHotkeys());

        Safe.Info("Stats the Spire initialized successfully");
    }

    /// <summary>
    /// Wait for SaveManager to initialize the active profile, then build the
    /// full career snapshot. The UI keeps its own retry path if the wait times
    /// out, so a slow cloud sync never blocks startup forever.
    /// </summary>
    private static async Task WarmHistoryAfterProfileAsync()
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!IsProfileReady() && DateTime.UtcNow < deadline)
            await Task.Delay(100);

        if (!IsProfileReady())
        {
            Safe.Warn("[Startup] SaveManager profile not initialized; history preload skipped; UI will retry.");
            return;
        }

        Safe.Info("[Startup] profile ready; loading run history snapshot");
        try
        {
            await Collection.RunHistoryAnalyzer.Instance.LoadAllAsync(null);
        }
        catch (Exception ex)
        {
            Safe.Warn($"Startup LoadAllAsync failed: {ex.Message}");
        }
    }

    private static bool IsProfileReady()
    {
        try
        {
            return SaveManager.Instance?.IsProfileInitialized == true;
        }
        catch
        {
            return false;
        }
    }

    private static void TryInstall(string name, Action action)
    {
        try { action(); }
        catch (Exception ex) { Safe.Warn($"[Harmony] {name} install failed: {ex.Message}"); }
    }

    private static void RegisterHotkeys()
    {
        // Wait for the scene tree, then register the RitsuLib runtime hotkey
        // and attach the UI panels to the root.
        Safe.RunAsync(async () =>
        {
            while (Engine.GetMainLoop() is not SceneTree sceneTree || sceneTree.Root == null)
            {
                await Task.Delay(100);
            }

            var tree = (SceneTree)Engine.GetMainLoop();
            var root = tree.Root;
            root.CallDeferred(Node.MethodName.AddChild, ContributionPanel.Instance);

            // Attach top-bar potion / card-drop indicators.
            CommunityStats.Patches.CombatUiOverlayPatch.Attach();

            // RitsuLib owns hotkey routing and text-input suppression.
            await HotkeyRegistration.InitializeAsync();
        });
    }
}
