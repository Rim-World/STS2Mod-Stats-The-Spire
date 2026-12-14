using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.Patches;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace StatsTheSpire.IndepAuditProbe;

/// <summary>
/// Independent audit probe written by the verification subagent. It is not
/// part of the deliverable. Checks the energy attribution regression found in
/// the first 1.20.0 snapshot, Loadout-style base-draw prefix ordering,
/// pending-summon cleanup after failures, and direct-call window gating.
/// </summary>
[ModInitializer("Initialize")]
public static class IndepAuditProbe
{
    private static int _pass;
    private static int _fail;
    private static int _skip;
    private static bool _started;
    private static bool _blockAutoPlay;

    // Summon test knobs.
    private static bool _throwAtAfterSummon;
    private static bool _throwAtModifySummon;
    private static int _beforeSummonCount = -99;
    private static int _afterSummonCount = -99;

    // Loadout-style base-draw override knobs.
    private static decimal? _baseOverride;
    private static int _baseOverrideMode; // 0 none, 1 First, 2 Last

    private static readonly FieldInfo? PendingField = typeof(OstySummonPatch).GetField(
        "_pendingSummons", BindingFlags.NonPublic | BindingFlags.Static);

    public static void Initialize()
    {
        GD.Print("[IndepAuditProbe] initialized");
        try
        {
            var harmony = new Harmony("test.indep_audit_probe_1200");
            var gateTarget = AccessTools.Method(typeof(NGame), "IsReleaseGame");
            if (gateTarget != null)
            {
                harmony.Patch(gateTarget,
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(IndepAuditProbe), nameof(ForceReleaseFalse))));
            }
            harmony.PatchAll(typeof(IndepAuditProbe).Assembly);
            GD.Print("[IndepAuditProbe] Harmony patched");
        }
        catch (Exception ex)
        {
            GD.Print($"[IndepAuditProbe] Harmony failed: {ex}");
        }

        try
        {
            var cm = CombatManager.Instance;
            if (cm != null)
            {
                cm.CombatBegan += OnCombatBegan;
                GD.Print("[IndepAuditProbe] CombatBegan subscribed");
            }
        }
        catch (Exception ex)
        {
            GD.Print($"[IndepAuditProbe] subscribe failed: {ex.Message}");
        }
    }

    public static bool ForceReleaseFalse(bool __result) => false;

    private static void Check(string name, bool ok, string detail)
    {
        GD.Print($"[IndepAuditProbe] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        if (ok) _pass++; else _fail++;
    }

    private static void Skip(string name, string detail)
    {
        GD.Print($"[IndepAuditProbe] SKIP {name}: {detail}");
        _skip++;
    }

    private static void OnCombatBegan(CombatState state)
    {
        if (_started) return;
        _started = true;
        _blockAutoPlay = true;
        TaskHelper.RunSafely(Run(state));
    }

    private static async Task Run(CombatState state)
    {
        try
        {
            var tree = Engine.GetMainLoop() as SceneTree;
            var me = LocalContext.GetMe(state.Players);
            Check("local-player", me != null, me?.Character.Id.Entry ?? "null");
            if (me == null)
            {
                Finish(tree);
                return;
            }

            if (!await WaitUntil(() => me.PlayerCombatState?.Phase == PlayerTurnPhase.Play, 15000))
            {
                Check("play-phase", false, $"phase={me.PlayerCombatState?.Phase}");
                Finish(tree);
                return;
            }
            Check("play-phase", true, "play");

            CheckPatchDiagnostics();
            await CheckEnergy(state, me);
            await CheckHandDraw(state, me);
            await CheckPendingSummons(state, me);

            Finish(tree);
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[IndepAuditProbe] fatal: {ex}");
            Finish(Engine.GetMainLoop() as SceneTree);
        }
    }

    // ── Patch diagnostics ───────────────────────────────────

    private static void CheckPatchDiagnostics()
    {
        try
        {
            var reset = AccessTools.Method(typeof(Hook), nameof(Hook.AfterEnergyReset));
            var info = reset == null ? null : Harmony.GetPatchInfo(reset);
            bool energyPostfix = info?.Postfixes.Any(p =>
                p.PatchMethod?.DeclaringType?.Name == "EnergyResetAttributionPatch") == true;
            Check("energy-reset-postfix-present", energyPostfix,
                $"postfixes=[{string.Join(",", info?.Postfixes.Select(p => p.PatchMethod?.DeclaringType?.Name) ?? Array.Empty<string>())}]");

            var ennui = FindType("EnnuiPower");
            if (ennui == null)
            {
                Skip("handdraw-ennui-patched", "EnnuiPower is v0.113+ content and is not loaded in v0.111.1");
                return;
            }
            MethodInfo? method = null;
            method = ennui.GetMethod("ModifyHandDraw",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly,
                null, new[] { typeof(Player), typeof(decimal) }, null);
            var pinfo = method == null ? null : Harmony.GetPatchInfo(method);
            bool ennuiPatched = pinfo?.Prefixes.Any(p =>
                p.PatchMethod?.DeclaringType == typeof(HandDrawAutoPatcher)) == true;
            Check("handdraw-ennui-patched", ennuiPatched,
                $"type={(ennui?.FullName ?? "missing")} prefixes={pinfo?.Prefixes.Count ?? 0}");
        }
        catch (Exception ex)
        {
            Check("patch-diagnostics", false, ex.ToString());
        }
    }

    private static Type? FindType(string name)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            Type[] ts;
            try { ts = a.GetTypes(); } catch { continue; }
            var t = ts.FirstOrDefault(x => x.Name == name);
            if (t != null) return t;
        }
        return null;
    }

    // ── Energy attribution regression ───────────────────────

    private static async Task CheckEnergy(CombatState state, Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            CombatTracker.Instance.OnCombatStart("audit_energy", "probe", 901);

            var earringCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "WhisperingEarring");
            if (earringCanon == null)
            {
                Check("energy-earring-present", false, "WhisperingEarring missing");
            }
            else
            {
                var relic = await RelicCmd.Obtain(earringCanon.ToMutable(), me);
                await Hook.AfterEnergyReset(state, me);
                int gained = Energy(CombatTracker.Instance.GetCurrentCombatData(), "WHISPERING_EARRING");
                Check("energy-earring-gained-per-turn", gained == 1, $"source=WHISPERING_EARRING EnergyGained={gained} (expected 1)");
                await RelicCmd.Remove(relic);
            }

            var demesneCanon = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().Name == "DemesnePower");
            if (demesneCanon == null)
            {
                Check("energy-demesne-present", false, "DemesnePower missing");
            }
            else
            {
                CombatTracker.Instance.OnCombatStart("audit_energy_demesne", "probe", 902);
                var dem = demesneCanon.ToMutable();
                await PowerCmd.Apply(ctx, dem, me.Creature, 2m, me.Creature, null, silent: true);
                var applied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == dem.GetType());
                Check("energy-demesne-applied", applied != null, applied?.Id.Entry ?? "missing");
                if (applied != null)
                {
                    ContributionMap.Instance.RecordPowerSource(applied.Id.Entry, "AUDIT_DEMESNE", "card", 1);
                    await Hook.AfterEnergyReset(state, me);
                    int gained = Energy(CombatTracker.Instance.GetCurrentCombatData(), "AUDIT_DEMESNE");
                    Check("energy-demesne-gained-per-turn", gained == 2, $"source=AUDIT_DEMESNE EnergyGained={gained} (expected 2)");
                    await PowerCmd.Remove(applied);
                }
            }
        }
        catch (Exception ex)
        {
            Check("energy-tests", false, ex.ToString());
        }
    }

    // ── Loadout-style base draw override ────────────────────

    private static async Task CheckHandDraw(CombatState state, Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            var fiddleCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "Fiddle");
            RelicModel? fiddle = null;
            if (fiddleCanon != null)
                fiddle = await RelicCmd.Obtain(fiddleCanon.ToMutable(), me);

            // 1) direct call outside the Hook window must not record.
            if (fiddle != null)
            {
                CombatTracker.Instance.OnCombatStart("audit_handdraw_direct", "probe", 911);
                int before = ContributionMap.Instance.PendingHandDrawNet;
                var fm = fiddle.GetType().GetMethod("ModifyHandDraw",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null, new[] { typeof(Player), typeof(decimal) }, null);
                object? direct = fm?.Invoke(fiddle, new object[] { me, 5m });
                int after = ContributionMap.Instance.PendingHandDrawNet;
                Check("handdraw-direct-call-not-recorded", before == 0 && after == 0,
                    $"directResult={direct} pendingBefore={before} pendingAfter={after}");
            }
            else
            {
                Check("handdraw-fiddle-present", false, "Fiddle missing");
            }

            // 2) baseline vs base=8 applied by a First-priority and a Last-priority prefix.
            var baseline = RunHandDraw(state, me, 0, "audit_handdraw_base");
            var first = RunHandDraw(state, me, 1, "audit_handdraw_first");
            var last = RunHandDraw(state, me, 2, "audit_handdraw_last");
            GD.Print($"[IndepAuditProbe] handdraw-with-fiddle baseline={baseline} first={first} last={last}");

            Check("loadout-first-result-shift", first.result == baseline.result + 3m,
                $"baseline={baseline.result} first={first.result}");
            Check("loadout-last-result-shift", last.result == baseline.result + 3m,
                $"baseline={baseline.result} last={last.result}");
            Check("loadout-first-attribution", first.fiddle == baseline.fiddle && first.untracked == baseline.untracked,
                $"FIDDLE base={baseline.fiddle} first={first.fiddle}; UNTRACKED base={baseline.untracked} first={first.untracked}");
            Check("loadout-last-attribution", last.fiddle == baseline.fiddle && last.untracked == baseline.untracked,
                $"FIDDLE base={baseline.fiddle} last={last.fiddle}; UNTRACKED base={baseline.untracked} last={last.untracked}");

            if (fiddle != null)
            {
                await RelicCmd.Remove(fiddle);
                var baseNo = RunHandDraw(state, me, 0, "audit_handdraw_base_nofiddle");
                var firstNo = RunHandDraw(state, me, 1, "audit_handdraw_first_nofiddle");
                var lastNo = RunHandDraw(state, me, 2, "audit_handdraw_last_nofiddle");
                GD.Print($"[IndepAuditProbe] handdraw-no-fiddle baseline={baseNo} first={firstNo} last={lastNo}");
                Check("loadout-nofiddle-first", firstNo.untracked == baseNo.untracked && firstNo.total == baseNo.total,
                    $"base UNTRACKED={baseNo.untracked} total={baseNo.total}; first UNTRACKED={firstNo.untracked} total={firstNo.total}");
                Check("loadout-nofiddle-last", lastNo.untracked == baseNo.untracked && lastNo.total == baseNo.total,
                    $"base UNTRACKED={baseNo.untracked} total={baseNo.total}; last UNTRACKED={lastNo.untracked} total={lastNo.total}");
            }
        }
        catch (Exception ex)
        {
            Check("handdraw-tests", false, ex.ToString());
        }
        finally
        {
            _baseOverrideMode = 0;
            _baseOverride = null;
        }
    }

    private static (decimal result, int cards, int fiddle, int untracked, int total) RunHandDraw(
        CombatState state, Player me, int mode, string encounter)
    {
        _baseOverrideMode = mode;
        _baseOverride = mode == 0 ? null : 8m;
        try
        {
            CombatTracker.Instance.OnCombatStart(encounter, "probe", 912);
            decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
            int cards = (int)Math.Ceiling(result);
            // Do NOT call BeginHandDrawAttribution here: the postfix of
            // Hook.ModifyHandDraw is what sets the base count. Calling it with
            // the default would mask a wrong base count.
            for (int i = 0; i < cards; i++)
                CombatTracker.Instance.OnCardDrawn(true);
            var data = CombatTracker.Instance.GetCurrentCombatData();
            int fiddle = data.Values.Where(a => a.SourceId == "FIDDLE" && a.OriginSourceId == null).Sum(a => a.CardsDrawn);
            int untracked = data.Values.Where(a => a.SourceId == "UNTRACKED" && a.OriginSourceId == null).Sum(a => a.CardsDrawn);
            int total = data.Values.Where(a => a.OriginSourceId == null).Sum(a => a.CardsDrawn);
            return (result, cards, fiddle, untracked, total);
        }
        finally
        {
            _baseOverrideMode = 0;
            _baseOverride = null;
        }
    }

    // ── Pending summon cleanup ──────────────────────────────

    private static async Task CheckPendingSummons(CombatState state, Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            var reanimate = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "REANIMATE");
            Check("summon-reanimate-present", reanimate != null, reanimate?.Id.Entry ?? "missing");
            if (reanimate == null) return;

            // normal summon: one pending at entry, none left after our prefix ran.
            CombatTracker.Instance.OnCombatStart("audit_pending_normal", "probe", 921);
            _beforeSummonCount = -99;
            _afterSummonCount = -99;
            await OstyCmd.Summon(ctx, me, 3m, reanimate);
            Check("pending-normal-before-after", _beforeSummonCount == 1 && _afterSummonCount == 0,
                $"before={_beforeSummonCount} after={_afterSummonCount}");

            // synchronous failure before the first await: ModifySummonAmount throws.
            CombatTracker.Instance.OnCombatStart("audit_pending_sync_failure", "probe", 922);
            bool syncThrew = false;
            _throwAtModifySummon = true;
            try
            {
                await OstyCmd.Summon(ctx, me, 3m, reanimate);
            }
            catch (Exception ex)
            {
                syncThrew = true;
                GD.Print($"[IndepAuditProbe] injected ModifySummonAmount failure: {ex.GetType().Name}");
            }
            finally
            {
                _throwAtModifySummon = false;
            }
            await Task.Delay(100);
            _beforeSummonCount = -99;
            _afterSummonCount = -99;
            await OstyCmd.Summon(ctx, me, 3m, reanimate);
            Check("pending-sync-failure-propagates", syncThrew, $"threw={syncThrew}");
            Check("pending-sync-failure-cleaned", _beforeSummonCount == 1 && _afterSummonCount == 0,
                $"nextSummon before={_beforeSummonCount} after={_afterSummonCount} (before must be 1; 2 means leak)");

            // async failure at the AfterSummon boundary: probe prefix throws.
            CombatTracker.Instance.OnCombatStart("audit_pending_async_failure", "probe", 923);
            bool asyncThrew = false;
            _throwAtAfterSummon = true;
            try
            {
                await OstyCmd.Summon(ctx, me, 4m, reanimate);
            }
            catch (Exception ex)
            {
                asyncThrew = true;
                GD.Print($"[IndepAuditProbe] injected AfterSummon failure: {ex.GetType().Name}");
            }
            finally
            {
                _throwAtAfterSummon = false;
            }
            await Task.Delay(100);
            _beforeSummonCount = -99;
            _afterSummonCount = -99;
            await OstyCmd.Summon(ctx, me, 5m, reanimate);
            Check("pending-async-failure-propagates", asyncThrew, $"threw={asyncThrew}");
            Check("pending-async-failure-cleaned", _beforeSummonCount == 1 && _afterSummonCount == 0,
                $"nextSummon before={_beforeSummonCount} after={_afterSummonCount} (before must be 1; 2 means leak)");
        }
        catch (Exception ex)
        {
            Check("pending-tests", false, ex.ToString());
        }
    }

    // ── Helpers ─────────────────────────────────────────────

    private static int Energy(IReadOnlyDictionary<string, ContributionAccum> data, string sourceId)
        => data.Values.Where(a => a.SourceId == sourceId && a.OriginSourceId == null).Sum(a => a.EnergyGained);

    private static int PendingCount()
    {
        try
        {
            var al = PendingField?.GetValue(null);
            if (al == null) return -1;
            var val = al.GetType().GetProperty("Value", BindingFlags.Public | BindingFlags.Instance)?.GetValue(al);
            if (val == null) return 0;
            var countProp = val.GetType().GetProperty("Count", BindingFlags.Public | BindingFlags.Instance);
            return countProp == null ? -2 : (int)countProp.GetValue(val)!;
        }
        catch
        {
            return -3;
        }
    }

    private static void Finish(SceneTree? tree)
    {
        GD.Print($"[IndepAuditProbe] RESULT {(_fail == 0 ? "PASS" : "FAIL")} pass={_pass} fail={_fail} skip={_skip}");
        tree?.Quit(_fail == 0 ? 0 : 1);
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(50);
        return condition();
    }

    // ── Harmony patches ─────────────────────────────────────

    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static class AutoPlayGate
    {
        private static bool Prefix(ref Task __result)
        {
            if (_blockAutoPlay)
            {
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifySummonAmount))]
    private static class SummonModifyGate
    {
        private static bool Prefix()
        {
            if (_throwAtModifySummon)
                throw new InvalidOperationException("audit-injected ModifySummonAmount failure");
            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterSummon))]
    private static class AfterSummonGate
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            if (_throwAtAfterSummon)
                throw new InvalidOperationException("audit-injected AfterSummon failure");
            return true;
        }

        [HarmonyPrefix]
        [HarmonyPriority(Priority.Last)]
        private static void LateEntry()
        {
            _afterSummonCount = PendingCount();
        }
    }

    // A separate First-priority prefix captures the pending count before our
    // mod's default-priority AfterSummon prefix pops it.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterSummon))]
    private static class AfterSummonEntryWatch
    {
        [HarmonyPrefix]
        [HarmonyPriority(Priority.First)]
        private static void EarlyEntry()
        {
            _beforeSummonCount = PendingCount();
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyHandDraw))]
    private static class LoadoutFirstBasePatch
    {
        [HarmonyPriority(Priority.First)]
        private static void Prefix(ref decimal originalCardCount)
        {
            if (_baseOverrideMode == 1 && _baseOverride.HasValue)
                originalCardCount = _baseOverride.Value;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyHandDraw))]
    private static class LoadoutLastBasePatch
    {
        [HarmonyPriority(Priority.Last)]
        private static void Prefix(ref decimal originalCardCount)
        {
            if (_baseOverrideMode == 2 && _baseOverride.HasValue)
                originalCardCount = _baseOverride.Value;
        }
    }
}
