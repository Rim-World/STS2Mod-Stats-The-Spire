using System.Diagnostics;
using System.Reflection;
using CommunityStats.Collection;
using CommunityStats.Util;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;

namespace CommunityStats.Patches;

/// <summary>
/// Generic adapter for value-modifier hand-draw hooks. Unlike effect hooks,
/// ModifyHandDraw / ModifyHandDrawLate return a new count; the cards are drawn
/// by the game after the hook context has ended. Every override (game and
/// mod) is patched once, its signed integer delta is recorded, and the plan is
/// settled against the actual hand size in Hook.ModifyHandDraw.
/// </summary>
public static class HandDrawAutoPatcher
{
    private const BindingFlags InstanceFlags =
        BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    [ThreadStatic] private static int _depth;
    [ThreadStatic] private static bool _inHookModify;

    private static Harmony? _harmony;
    private static HarmonyMethod? _prefix;
    private static HarmonyMethod? _postfix;
    private static HarmonyMethod? _finalizer;
    private static bool _globalHooksInstalled;

    private static readonly HashSet<Assembly> ScannedAssemblies = new();
    private static readonly List<MethodInfo> Candidates = new();
    private static readonly HashSet<MethodBase> Completed = new();
    private static readonly Dictionary<MethodBase, string> Failures = new();
    private static readonly List<string> ForeignPatches = new();
    private static string _lastSummary = "not scanned";

    public static string DescribeLastPass()
    {
        var text = _lastSummary;
        if (Failures.Count > 0)
            text += " failed=[" + string.Join("; ", Failures.Select(f => $"{f.Key.DeclaringType?.Name}.{f.Key.Name}:{f.Value}")) + "]";
        if (ForeignPatches.Count > 0)
            text += " foreign=[" + string.Join("; ", ForeignPatches) + "]";
        return text;
    }

    public static IReadOnlyList<string> GetForeignPatches() => ForeignPatches;

    public static void Attach(Harmony harmony)
    {
        _harmony = harmony;
        _prefix = new HarmonyMethod(AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(BeforeModelModify)));
        _postfix = new HarmonyMethod(AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(AfterModelModify)));
        _finalizer = new HarmonyMethod(AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(FinalizeModelModify)));
        EnsureGlobalHooks();
    }

    private static void EnsureGlobalHooks()
    {
        if (_harmony == null || _globalHooksInstalled) return;
        try
        {
            var modify = AccessTools.Method(typeof(Hook), nameof(Hook.ModifyHandDraw));
            if (modify == null)
            {
                Safe.Warn("[HandDrawAutoPatch] Hook.ModifyHandDraw not found");
                return;
            }

            var beforeMethod = new HarmonyMethod(AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(BeforeHookModifyHandDraw)));
            var afterMethod = new HarmonyMethod(AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(AfterHookModifyHandDraw)));
            var finalizerMethod = new HarmonyMethod(
                AccessTools.Method(typeof(HandDrawAutoPatcher), nameof(FinalizeHookModifyHandDraw)));
            _harmony.Patch(modify, prefix: beforeMethod, postfix: afterMethod, finalizer: finalizerMethod);
            _globalHooksInstalled = true;
            Safe.Info("[HandDrawAutoPatch] global Hook.ModifyHandDraw installed");
        }
        catch (Exception ex)
        {
            Safe.Warn($"[HandDrawAutoPatch] global hooks failed: {ex.Message}");
        }
    }

    /// <summary>Scan new assemblies and patch (or retry) every hand-draw override.</summary>
    public static void EnsurePatched()
    {
        if (_harmony == null || _prefix == null || _postfix == null || _finalizer == null) return;
        EnsureGlobalHooks();
        var sw = Stopwatch.StartNew();
        try
        {
            int newCandidates = DiscoverNewCandidates();
            int patched = 0, already = 0, failed = 0;
            bool attempted = newCandidates > 0;
            foreach (var method in Candidates.ToArray())
            {
                if (Completed.Contains(method)) continue;
                attempted = true;
                var info = Harmony.GetPatchInfo(method);
                bool ours = info != null && info.Prefixes.Any(p =>
                    p.owner == _harmony.Id && p.PatchMethod == _prefix.method);
                if (ours)
                {
                    Completed.Add(method);
                    Failures.Remove(method);
                    already++;
                    continue;
                }

                if (info != null)
                {
                    var owners = info.Prefixes.Select(p => p.owner)
                        .Concat(info.Postfixes.Select(p => p.owner))
                        .Where(o => o != _harmony.Id)
                        .Distinct(StringComparer.Ordinal)
                        .ToList();
                    if (owners.Count > 0)
                    {
                        var label = $"{method.DeclaringType?.FullName}.{method.Name}<-{string.Join(",", owners)}";
                        if (!ForeignPatches.Contains(label))
                        {
                            ForeignPatches.Add(label);
                            Safe.Info($"[HandDrawAutoPatch] shared method {label}");
                        }
                    }
                }

                try
                {
                    _harmony.Patch(method, prefix: _prefix, postfix: _postfix, finalizer: _finalizer);
                    Completed.Add(method);
                    Failures.Remove(method);
                    patched++;
                }
                catch (Exception ex)
                {
                    failed++;
                    Failures[method] = ex.Message;
                    Safe.Warn($"[HandDrawAutoPatch] {method.DeclaringType?.FullName}.{method.Name}: {ex.Message}");
                }
            }

            sw.Stop();
            if (attempted || newCandidates > 0)
            {
                _lastSummary = $"newCandidates={newCandidates} overrides={Candidates.Count} " +
                               $"patched={patched} already={already} failed={failed} " +
                               $"sharedMethods={ForeignPatches.Count} elapsedMs={sw.ElapsedMilliseconds}";
                Safe.Info($"[HandDrawAutoPatch] {_lastSummary}");
            }
        }
        catch (Exception ex)
        {
            Safe.Warn($"[HandDrawAutoPatch] scan deferred: {ex.Message}");
        }
    }

    private static int DiscoverNewCandidates()
    {
        int added = 0;
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies().ToArray())
        {
            if (assembly.IsDynamic) continue;
            if (!ScannedAssemblies.Add(assembly)) continue;

            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = ex.Types.Where(t => t != null).ToArray()!;
            }
            catch
            {
                continue;
            }

            foreach (var type in types)
            {
                try
                {
                    if (type == null || type.IsAbstract || type.IsInterface || type.IsGenericTypeDefinition)
                        continue;
                    if (!typeof(AbstractModel).IsAssignableFrom(type)) continue;

                    foreach (var name in new[] { nameof(AbstractModel.ModifyHandDraw), nameof(AbstractModel.ModifyHandDrawLate) })
                    {
                        var method = type.GetMethod(name, InstanceFlags | BindingFlags.DeclaredOnly,
                            null, new[] { typeof(Player), typeof(decimal) }, null);
                        if (!IsOverride(method)) continue;
                        if (Candidates.Any(c => c.MethodHandle == method!.MethodHandle)) continue;
                        Candidates.Add(method!);
                        added++;
                    }
                }
                catch
                {
                    // A malformed third-party type must not abort the scan.
                }
            }
        }
        return added;
    }

    private static bool IsOverride(MethodInfo? method)
    {
        if (method == null || method.IsAbstract || method.IsStatic || method.ContainsGenericParameters)
            return false;
        if (method.ReturnType != typeof(decimal)) return false;
        var baseDefinition = method.GetBaseDefinition();
        if (baseDefinition.MethodHandle == method.MethodHandle || baseDefinition.DeclaringType == null) return false;
        return typeof(AbstractModel).IsAssignableFrom(baseDefinition.DeclaringType);
    }

    // ── Per-override prefix / postfix / finalizer ───────────

    public static void BeforeModelModify(out int __state)
    {
        __state = _depth;
        _depth++;
    }

    public static void AfterModelModify(object __instance, Player __0, decimal __1,
        decimal __result, int __state)
    {
        _depth = __state;
        if (__state != 0 || !_inHookModify) return; // only the outermost Hook call records
        Safe.Run(() => RecordDelta(__instance as AbstractModel, __0, __1, __result));
    }

    public static void FinalizeModelModify(int __state)
    {
        _depth = __state;
    }

    private static void RecordDelta(AbstractModel? model, Player? player, decimal input, decimal result)
    {
        if (model == null || player == null) return;
        if (!CombatHistoryPatch.IsLocalPlayer(player)) return;

        // The game draws Math.Ceiling(handDraw) cards. Per-model ceiling
        // deltas telescope to the final ceiling difference and keep fractional
        // modifiers consistent with the cards the player really draws.
        int delta = (int)Math.Ceiling(result) - (int)Math.Ceiling(input);
        if (delta == 0) return;

        var modelId = model.Id?.Entry;
        if (string.IsNullOrEmpty(modelId))
        {
            ContributionMap.Instance.RecordHandDrawBonus("UNTRACKED", "untracked", delta);
            return;
        }

        switch (model)
        {
            case PowerModel power:
                RecordPowerDelta(power, modelId, delta);
                break;
            case RelicModel:
                ContributionMap.Instance.RecordHandDrawBonus(modelId, "relic", delta);
                break;
            case PotionModel:
                ContributionMap.Instance.RecordHandDrawBonus(modelId, "potion", delta);
                break;
            case CardModel:
                ContributionMap.Instance.RecordHandDrawBonus(modelId, "card", delta);
                break;
            default:
                ContributionMap.Instance.RecordHandDrawBonus(modelId, "power", delta);
                break;
        }
    }

    private static void RecordPowerDelta(PowerModel power, string powerId, int delta)
    {
        var mapped = ContributionMap.Instance.GetPowerSources(powerId);
        if (mapped != null && mapped.Count > 0)
        {
            // Includes the largest-remainder split across every recorded
            // source and preserves the sign for negative modifiers.
            foreach (var share in ContributionMap.Instance.DistributeByPowerSources(powerId, delta))
                ContributionMap.Instance.RecordHandDrawBonus(share.sourceId, share.sourceType, share.amount);
            return;
        }

        if (string.Equals(CombatTracker.Instance.ActivePowerId, powerId, StringComparison.Ordinal)
            && !string.IsNullOrEmpty(CombatTracker.Instance.ActivePowerSourceId))
        {
            ContributionMap.Instance.RecordHandDrawBonus(
                CombatTracker.Instance.ActivePowerSourceId!,
                CombatTracker.Instance.ActivePowerSourceType ?? "card", delta);
            return;
        }

        try
        {
            var owner = power.Owner;
            if (owner != null && !owner.IsPlayer)
            {
                var debuff = ContributionMap.Instance.GetDebuffHeadSource(owner.GetHashCode(), powerId);
                if (debuff != null)
                {
                    ContributionMap.Instance.RecordHandDrawBonus(debuff.SourceId, debuff.SourceType, delta);
                    return;
                }
            }
        }
        catch
        {
            // Fall through to the power row.
        }

        ContributionMap.Instance.RecordHandDrawBonus(powerId, "power", delta);
    }

    // ── Aggregate hand-draw hooks ───────────────────────────

    public static void BeforeHookModifyHandDraw(Player player, decimal originalCardCount,
        out bool __state)
    {
        __state = false;
        if (!CombatHistoryPatch.IsLocalPlayer(player)) return;
        __state = true;
        _inHookModify = true;
        _depth = 0;
        // A failed or interrupted previous window must not leak entries into
        // this hand draw.
        ContributionMap.Instance.ClearPendingHandDrawBonus();
    }

    public static void AfterHookModifyHandDraw(decimal __result, decimal originalCardCount,
        bool __state)
    {
        if (!__state) return;
        _inHookModify = false;
        Safe.Run(() =>
        {
            // Use the final originalCardCount after every prefix (Loadout and
            // similar mods may rewrite it) and the same ceiling rule as the
            // actual draw command.
            int baseCount = (int)Math.Ceiling(originalCardCount);
            int actualExtra = Math.Max(0, (int)Math.Ceiling(__result) - baseCount);
            CombatTracker.Instance.BeginHandDrawAttribution(baseCount);
            ContributionMap.Instance.FinalizeHandDrawPlan(actualExtra);
        });
    }

    public static void FinalizeHookModifyHandDraw(Exception? __exception, bool __state)
    {
        if (!__state) return;
        _inHookModify = false;
        _depth = 0;
        if (__exception != null)
            ContributionMap.Instance.ClearPendingHandDrawBonus();
    }
}
