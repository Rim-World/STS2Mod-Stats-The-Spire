using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.Config;
using CommunityStats.Patches;
using CommunityStats.UI;
using CommunityStats.Util;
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

namespace StatsTheSpire.ReviewFixProbe;

/// <summary>
/// Test-only probe for 082-R fixes in 1.20.0. It exercises real game hooks
/// and models, plus pure allocation/display cases, then quits with the
/// process exit code reflecting pass/fail.
/// </summary>
[ModInitializer("Initialize")]
public static class ReviewFixProbe
{
    private static int _pass;
    private static int _fail;
    private static bool _started;
    private static bool _blockAutoPlay;
    [ThreadStatic] private static bool _probeAutoPlay;
    private static decimal? _summonOverride;
    private static bool _throwAtAfterSummon;
    private static int _afterSummonEntryTotal = -1;

    public static void Initialize()
    {
        GD.Print("[ReviewFixProbe] initialized");
        try
        {
            var harmony = new Harmony("test.review_fix_probe_1200");
            var gateTarget = AccessTools.Method(typeof(NGame), "IsReleaseGame");
            if (gateTarget != null)
            {
                harmony.Patch(gateTarget,
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(ReviewFixProbe), nameof(ForceReleaseFalse))));
            }
            harmony.PatchAll(typeof(ReviewFixProbe).Assembly);
            GD.Print("[ReviewFixProbe] Harmony patched");
        }
        catch (Exception ex)
        {
            GD.Print($"[ReviewFixProbe] Harmony failed: {ex}");
        }

        try
        {
            var cm = CombatManager.Instance;
            if (cm != null)
            {
                cm.CombatBegan += OnCombatBegan;
                GD.Print("[ReviewFixProbe] CombatBegan subscribed");
            }
        }
        catch (Exception ex)
        {
            GD.Print($"[ReviewFixProbe] subscribe failed: {ex.Message}");
        }
    }

    public static bool ForceReleaseFalse(bool __result) => false;

    private static void Check(string name, bool ok, string detail)
    {
        GD.Print($"[ReviewFixProbe] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        if (ok) _pass++; else _fail++;
    }

    private static void Skip(string name, string detail)
    {
        GD.Print($"[ReviewFixProbe] SKIP {name}: {detail}");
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
            CheckAllocationMath();
            CheckDisplayViews();
            await CheckHandDraw(state, me);
            await CheckSummon(state, me);
            CheckPersistence();

            Finish(tree);
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[ReviewFixProbe] fatal: {ex}");
            Finish(Engine.GetMainLoop() as SceneTree);
        }
    }

    // ── Patch diagnostics ──────────────────────────────────

    private static void CheckPatchDiagnostics()
    {
        var hd = HandDrawAutoPatcher.DescribeLastPass();
        var pw = PowerHookAutoPatcher.DescribeLastPass();
        GD.Print($"[ReviewFixProbe] handdraw-diag: {hd}");
        GD.Print($"[ReviewFixProbe] power-diag: {pw}");
        Check("handdraw-no-failures", hd.Contains("failed=0"), hd);
        Check("power-no-failures", PowerHookAutoPatcher.GetFailures().Count == 0, $"failures={PowerHookAutoPatcher.GetFailures().Count}");

        CheckMethodPatched("Pendulum", "ModifyHandDraw");
        CheckMethodPatched("Fiddle", "ModifyHandDraw");
        CheckMethodPatched("BigMushroom", "ModifyHandDraw");
        CheckMethodPatched("STS1Port.Powers.Sts1BrutalityPower", "ModifyHandDraw");
        CheckMethodPatched("Hermit.HermitCode.Powers.FatalDesirePower", "ModifyHandDraw");
        CheckMethodPatched("Champ.ChampCode.Stance.ChampUltimateStance", "ModifyHandDraw");
        CheckMethodPatched("MegaCrit.Sts2.Core.Models.Powers.MindRotPower", "ModifyHandDraw");
        CheckMethodPatched("MegaCrit.Sts2.Core.Models.Powers.AmnesiaPower", "ModifyHandDraw");

        // The Watcher Rushdown hook should still receive the context prefix.
        try
        {
            var rushdown = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().Name == "RushdownPower");
            if (rushdown != null)
            {
                var hook = rushdown.GetType().GetMethod("AfterCardChangedPiles", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                var info = hook == null ? null : Harmony.GetPatchInfo(hook);
                bool ok = info?.Prefixes.Any(p => p.PatchMethod.DeclaringType == typeof(PowerHookContextPatcher)) == true;
                Check("rushdown-context-prefix", ok, ok ? "present" : "missing");
            }
            else Skip("rushdown-context-prefix", "RushdownPower not loaded");
        }
        catch (Exception ex)
        {
            Check("rushdown-context-prefix", false, ex.Message);
        }
    }

    private static void CheckMethodPatched(string typeNameFragment, string methodName)
    {
        try
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .SelectMany(a => { try { return a.GetTypes(); } catch { return Array.Empty<Type>(); } })
                .FirstOrDefault(t => t.FullName == typeNameFragment || t.Name == typeNameFragment || (t.FullName?.EndsWith("." + typeNameFragment) ?? false));
            if (type == null)
            {
                Skip($"handdraw-patch:{typeNameFragment}.{methodName}", "type not loaded");
                return;
            }
            var method = type.GetMethod(methodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, new[] { typeof(Player), typeof(decimal) }, null);
            var info = method == null ? null : Harmony.GetPatchInfo(method);
            bool ok = info != null && info.Prefixes.Any(p => p.PatchMethod.DeclaringType == typeof(HandDrawAutoPatcher));
            Check($"handdraw-patch:{type.Name}.{methodName}", ok, ok ? $"prefixes={info!.Prefixes.Count} postfixes={info.Postfixes.Count}" : "no HandDrawAutoPatcher prefix");
        }
        catch (Exception ex)
        {
            Check($"handdraw-patch:{typeNameFragment}.{methodName}", false, ex.Message);
        }
    }

    // ── Pure allocation ────────────────────────────────────

    private static void CheckAllocationMath()
    {
        try
        {
            var equal = ContributionAllocation.Allocate(new List<(string, string, int)>
            {
                ("A", "card", 1), ("B", "card", 1), ("C", "card", 1),
            }, 2);
            Check("alloc-equal-2", equal.Count == 2 && equal.All(e => e.amount == 1) && equal.Sum(e => e.amount) == 2,
                string.Join(",", equal.Select(e => $"{e.sourceId}={e.amount}")));

            var weighted = ContributionAllocation.Allocate(new List<(string, string, int)>
            {
                ("A", "card", 1), ("B", "card", 2), ("C", "card", 3),
            }, 2);
            Check("alloc-weighted-2", weighted.Count == 2 && weighted.All(e => e.amount == 1) && weighted.Sum(e => e.amount) == 2,
                string.Join(",", weighted.Select(e => $"{e.sourceId}={e.amount}")));

            var negative = ContributionAllocation.Allocate(new List<(string, string, int)>
            {
                ("A", "card", 1), ("B", "card", 2), ("C", "card", 3),
            }, -2);
            Check("alloc-negative-2", negative.Sum(e => e.amount) == -2 && negative.All(e => e.amount < 0),
                string.Join(",", negative.Select(e => $"{e.sourceId}={e.amount}")));

            var map = ContributionMap.Instance;
            map.Clear();
            map.RecordPowerSource("PROBE_FAIR_POWER", "PROBE_A", "card", 1);
            map.RecordPowerSource("PROBE_FAIR_POWER", "PROBE_B", "card", 1);
            map.RecordPowerSource("PROBE_FAIR_POWER", "PROBE_C", "card", 1);
            var distributed = map.DistributeByPowerSources("PROBE_FAIR_POWER", 2);
            Check("distribute-equal-2", distributed.Count == 2 && distributed.Sum(d => d.amount) == 2 && distributed.All(d => d.amount == 1),
                string.Join(",", distributed.Select(d => $"{d.sourceId}={d.amount}")));

            map.Clear();
            map.RecordPowerSource("PROBE_HANDDRAW_POWER", "PROBE_A", "card", 1);
            map.RecordPowerSource("PROBE_HANDDRAW_POWER", "PROBE_B", "card", 1);
            map.RecordPowerSource("PROBE_HANDDRAW_POWER", "PROBE_C", "card", 1);
            map.RecordHandDrawBonus("PROBE_A", "card", 1);
            map.RecordHandDrawBonus("PROBE_B", "card", 1);
            map.RecordHandDrawBonus("PROBE_C", "card", -1);
            map.FinalizeHandDrawPlan(1);
            int net = map.PendingHandDrawNet;
            bool firstGets = false;
            for (int i = 0; i < net; i++)
            {
                var consumed = map.ConsumeOneHandDrawBonus();
                if (consumed?.sourceId == "PROBE_A") firstGets = true;
            }
            Check("handdraw-net-positive", net == 1 && firstGets, $"net={net} firstGets={firstGets}");

            map.Clear();
            map.RecordHandDrawBonus("PROBE_A", "card", 2);
            map.RecordHandDrawBonus("PROBE_B", "card", -1);
            map.FinalizeHandDrawPlan(1);
            Check("handdraw-net-cancel", map.PendingHandDrawNet == 1, $"net={map.PendingHandDrawNet}");

            map.Clear();
            map.RecordHandDrawBonus("PROBE_A", "card", 2);
            map.FinalizeHandDrawPlan(0);
            Check("handdraw-zero-clears", map.PendingHandDrawNet == 0, $"net={map.PendingHandDrawNet}");

            map.Clear();

            // Effect-hook draws from one power with two sources rotate over
            // the weighted ticket ring: first draw A, second draw B.
            CombatTracker.Instance.OnCombatStart("probe_powerdraw_multi", "probe", 99);
            map.RecordPowerSource("PROBE_EFFECT_POWER", "PROBE_EFFECT_A", "card", 1);
            map.RecordPowerSource("PROBE_EFFECT_POWER", "PROBE_EFFECT_B", "card", 1);
            CombatTracker.Instance.SetActivePowerSourceManual("PROBE_EFFECT_POWER", "PROBE_EFFECT_A", "card");
            CombatTracker.Instance.OnCardDrawn(false);
            CombatTracker.Instance.OnCardDrawn(false);
            Check("effect-multisource-rotation", Drawn("PROBE_EFFECT_A") == 1 && Drawn("PROBE_EFFECT_B") == 1,
                $"A={Drawn("PROBE_EFFECT_A")} B={Drawn("PROBE_EFFECT_B")}");

            map.Clear();
            // Known net smaller than the actual extra count: the difference
            // must go to UNTRACKED without diluting known sources' net share.
            map.RecordHandDrawBonus("PROBE_NET_A", "card", 5);
            map.RecordHandDrawBonus("PROBE_NET_B", "card", -2);
            map.FinalizeHandDrawPlan(6);
            int netA = 0, netU = 0;
            for (int i = 0; i < 6; i++)
            {
                var c = map.ConsumeOneHandDrawBonus();
                if (c?.sourceId == "PROBE_NET_A") netA++;
                if (c?.sourceId == "UNTRACKED") netU++;
            }
            Check("handdraw-gap-untracked", netA == 3 && netU == 3, $"A={netA} UNTRACKED={netU}");

            map.Clear();
            map.RecordHandDrawBonus("PROBE_NET_A", "card", 1);
            map.RecordHandDrawBonus("PROBE_NET_B", "card", -2);
            map.FinalizeHandDrawPlan(3);
            int zeroNetA = 0, zeroNetU = 0;
            for (int i = 0; i < 3; i++)
            {
                var c = map.ConsumeOneHandDrawBonus();
                if (c?.sourceId == "PROBE_NET_A") zeroNetA++;
                if (c?.sourceId == "UNTRACKED") zeroNetU++;
            }
            Check("handdraw-zero-net-all-untracked", zeroNetA == 0 && zeroNetU == 3,
                $"A={zeroNetA} UNTRACKED={zeroNetU}");

            // Cards beyond the base hand size that were not planned (for
            // example Innate cards) are still extra draws and go to UNTRACKED.
            CombatTracker.Instance.OnCombatStart("probe_innate_extra", "probe", 98);
            CombatTracker.Instance.BeginHandDrawAttribution(5);
            for (int i = 0; i < 7; i++) CombatTracker.Instance.OnCardDrawn(true);
            Check("innate-extra-untracked", Drawn("UNTRACKED") == 2, $"UNTRACKED={Drawn("UNTRACKED")}");

            CombatTracker.Instance.OnCombatStart("probe_custom_base", "probe", 97);
            CombatTracker.Instance.BeginHandDrawAttribution(2);
            for (int i = 0; i < 4; i++) CombatTracker.Instance.OnCardDrawn(true);
            Check("custom-base-extra-untracked", Drawn("UNTRACKED") == 2, $"UNTRACKED={Drawn("UNTRACKED")}");

            map.Clear();
        }
        catch (Exception ex)
        {
            Check("allocation-math", false, ex.ToString());
        }
    }

    // ── Shared display view ────────────────────────────────

    private static void CheckDisplayViews()
    {
        try
        {
            var mixed = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum { SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5 },
                ["REANIMATE"] = new ContributionAccum
                {
                    SourceId = "REANIMATE", SourceType = "card", OriginSourceId = "OSTY", PetAbsorbed = 5,
                },
            };
            var view = ContributionDisplayViews.BuildDefenseView(mixed);
            var parent = view.Values.FirstOrDefault(a => a.SourceId == "OSTY" && a.OriginSourceId == null);
            var child = view.Values.FirstOrDefault(a => a.OriginSourceId == "OSTY");
            Check("display-mixed-parent", parent?.PetAbsorbed == 10, $"parent={parent?.PetAbsorbed}");
            Check("display-mixed-child-zero", child == null || child.PetAbsorbed == 0, $"child={child?.PetAbsorbed}");
            Check("display-raw-unchanged", mixed["OSTY"].PetAbsorbed == 5 && mixed["REANIMATE"].PetAbsorbed == 5,
                $"rawParent={mixed["OSTY"].PetAbsorbed} rawChild={mixed["REANIMATE"].PetAbsorbed}");

            var noParent = new Dictionary<string, ContributionAccum>
            {
                ["REANIMATE"] = new ContributionAccum
                {
                    SourceId = "REANIMATE", SourceType = "card", OriginSourceId = "OSTY", PetAbsorbed = 7,
                },
            };
            var view2 = ContributionDisplayViews.BuildDefenseView(noParent);
            var synth = view2.Values.FirstOrDefault(a => a.SourceId == "OSTY" && a.OriginSourceId == null);
            Check("display-child-only", synth?.PetAbsorbed == 7, $"syntheticParent={synth?.PetAbsorbed}");

            var chartData = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum { SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5 },
                ["REANIMATE"] = new ContributionAccum { SourceId = "REANIMATE", SourceType = "card", PetSummoned = 6 },
                ["INVOKE"] = new ContributionAccum { SourceId = "INVOKE", SourceType = "card", PetSummoned = 2 },
            };
            var chart = ContributionChart.Create(chartData, "probe");
            var labels = new HashSet<string>();
            CollectLabels(chart, labels);
            Check("chart-summon-header", labels.Contains(L.Get("chart.summon")), L.Get("chart.summon"));
            Check("chart-summon-values", labels.Contains("6  (75.0%)") && labels.Contains("2  (25.0%)"),
                string.Join(" | ", labels.Where(l => l.Contains("75.0") || l.Contains("25.0"))));
            chart.Free();
        }
        catch (Exception ex)
        {
            Check("display-views", false, ex.ToString());
        }
    }

    // ── Real hand-draw hooks ───────────────────────────────

    private static async Task CheckHandDraw(CombatState state, Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            // v0.111.1 auto-selects the Silent for this seed. Her starter
            // relic adds +2 to the first hand draw, so remove it to keep the
            // exact-result assertions independent of the selected character.
            // On v0.115.0 (Defect) this is a no-op.
            var starterDrawRelic = me.Relics.FirstOrDefault(r => r.GetType().Name == "RingOfTheSnake");
            if (starterDrawRelic != null)
            {
                await RelicCmd.Remove(starterDrawRelic);
                GD.Print("[ReviewFixProbe] normalized: removed RingOfTheSnake (+2 first-turn hand draw)");
            }
            CombatTracker.Instance.OnCombatStart("probe_handdraw_fiddle", "probe", 1);

            var fiddleCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "Fiddle");
            if (fiddleCanon != null)
            {
                var fiddle = await RelicCmd.Obtain(fiddleCanon.ToMutable(), me);
                int before = Drawn("FIDDLE");
                int beforeUnknown = Drawn("UNTRACKED");
                decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                SimulateHandDraw((int)result);
                Check("fiddle-result", (int)result == 7, $"result={result}");
                Check("fiddle-cards", Drawn("FIDDLE") == before + 2 && Drawn("UNTRACKED") == beforeUnknown,
                    $"FIDDLE={before}->{Drawn("FIDDLE")} UNTRACKED={beforeUnknown}->{Drawn("UNTRACKED")}");
                await RelicCmd.Remove(fiddle);
            }
            else Check("fiddle-present", false, "Fiddle relic missing");

            // Pendulum: TurnsSeen=0 makes its ModifyHandDraw return count+1.
            var pendulumCanon = ModelDb.AllRelics.FirstOrDefault(r => r.GetType().Name == "Pendulum");
            if (pendulumCanon != null)
            {
                CombatTracker.Instance.OnCombatStart("probe_handdraw_pendulum", "probe", 2);
                var pendulum = await RelicCmd.Obtain(pendulumCanon.ToMutable(), me);
                pendulum.GetType().GetProperty("TurnsSeen")?.SetValue(pendulum, 0);
                int beforeUnknown = Drawn("UNTRACKED");
                decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                SimulateHandDraw((int)result);
                Check("pendulum-result", (int)result == 6, $"result={result}");
                Check("pendulum-cards", Drawn("PENDULUM") == 1 && Drawn("UNTRACKED") == beforeUnknown,
                    $"PENDULUM={Drawn("PENDULUM")} UNTRACKED={beforeUnknown}->{Drawn("UNTRACKED")}");
                await RelicCmd.Remove(pendulum);
            }
            else Check("pendulum-present", false, "Pendulum relic missing");

            // STS1Port real third-party power: ModifyHandDraw adds Amount.
            var steelCanon = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().FullName == "STS1Port.Powers.Sts1BrutalityPower");
            if (steelCanon != null)
            {
                CombatTracker.Instance.OnCombatStart("probe_handdraw_steel", "probe", 3);
                var steel = steelCanon.ToMutable();
                await PowerCmd.Apply(ctx, steel, me.Creature, 2m, me.Creature, null, silent: true);
                var applied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == steel.GetType());
                Check("steel-power-applied", applied != null, applied?.Id.Entry ?? "missing");
                if (applied != null)
                {
                    ContributionMap.Instance.RecordPowerSource(applied.Id.Entry, "PROBE_STEEL", "card", 1);
                    int beforeUnknown = Drawn("UNTRACKED");
                    decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                    SimulateHandDraw((int)result);
                    Check("steel-result", (int)result == 7, $"result={result}");
                    Check("steel-cards", Drawn("PROBE_STEEL") == 2 && Drawn("UNTRACKED") == beforeUnknown,
                        $"PROBE_STEEL={Drawn("PROBE_STEEL")} UNTRACKED={beforeUnknown}->{Drawn("UNTRACKED")}");
                    await PowerCmd.Remove(applied);
                }
            }
            else Check("steel-present", false, "STS1Port Sts1BrutalityPower missing");

            // Hermit real third-party power.
            var fatalCanon = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().FullName == "Hermit.HermitCode.Powers.FatalDesirePower");
            if (fatalCanon != null)
            {
                CombatTracker.Instance.OnCombatStart("probe_handdraw_fatal", "probe", 4);
                var fatal = fatalCanon.ToMutable();
                await PowerCmd.Apply(ctx, fatal, me.Creature, 1m, me.Creature, null, silent: true);
                var applied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == fatal.GetType());
                Check("fatal-power-applied", applied != null, applied?.Id.Entry ?? "missing");
                if (applied != null)
                {
                    ContributionMap.Instance.RecordPowerSource(applied.Id.Entry, "PROBE_FATAL", "card", 1);
                    decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                    SimulateHandDraw((int)result);
                    Check("fatal-result", (int)result == 6, $"result={result}");
                    Check("fatal-cards", Drawn("PROBE_FATAL") == 1, $"PROBE_FATAL={Drawn("PROBE_FATAL")}");
                    await PowerCmd.Remove(applied);
                }
            }
            else Skip("handdraw-fatal", "Hermit FatalDesirePower not loaded (Downfall requires v0.115.0)");

            // One power with two sources: draw split follows the recorded amounts.
            if (steelCanon != null)
            {
                CombatTracker.Instance.OnCombatStart("probe_handdraw_multisource", "probe", 5);
                var steel = steelCanon.ToMutable();
                await PowerCmd.Apply(ctx, steel, me.Creature, 2m, me.Creature, null, silent: true);
                var applied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == steel.GetType());
                if (applied != null)
                {
                    ContributionMap.Instance.RecordPowerSource(applied.Id.Entry, "PROBE_DRAW_A", "card", 1);
                    ContributionMap.Instance.RecordPowerSource(applied.Id.Entry, "PROBE_DRAW_B", "card", 1);
                    decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                    SimulateHandDraw((int)result);
                    Check("draw-multisource-split",
                        Drawn("PROBE_DRAW_A") == 1 && Drawn("PROBE_DRAW_B") == 1,
                        $"A={Drawn("PROBE_DRAW_A")} B={Drawn("PROBE_DRAW_B")} result={result}");
                    await PowerCmd.Remove(applied);
                }
            }

            // Positive + negative: steel +3, MindRot -1 => net +2 for steel.
            var mindRotCanon = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().Name == "MindRotPower");
            if (steelCanon != null && mindRotCanon != null)
            {
                CombatTracker.Instance.OnCombatStart("probe_handdraw_neg", "probe", 6);
                var steel = steelCanon.ToMutable();
                await PowerCmd.Apply(ctx, steel, me.Creature, 3m, me.Creature, null, silent: true);
                var steelApplied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == steel.GetType());
                var mindRot = mindRotCanon.ToMutable();
                await PowerCmd.Apply(ctx, mindRot, me.Creature, 1m, me.Creature, null, silent: true);
                var mindApplied = me.Creature.Powers.FirstOrDefault(p => p.GetType() == mindRot.GetType());
                Check("negative-power-applied", mindApplied != null, mindApplied?.Id.Entry ?? "missing");
                if (steelApplied != null && mindApplied != null)
                {
                    ContributionMap.Instance.RecordPowerSource(steelApplied.Id.Entry, "PROBE_STEEL_NET", "card", 1);
                    decimal result = Hook.ModifyHandDraw(state, me, 5m, out _);
                    SimulateHandDraw((int)result);
                    Check("negative-net-result", (int)result == 7, $"result={result}");
                    Check("negative-net-cards",
                        Drawn("PROBE_STEEL_NET") == 2 && Drawn("MIND_ROT_POWER") == 0,
                        $"STEEL={Drawn("PROBE_STEEL_NET")} MIND_ROT={Drawn("MIND_ROT_POWER")} result={result}");
                    await PowerCmd.Remove(steelApplied);
                    await PowerCmd.Remove(mindApplied);
                }
            }
            else Skip("handdraw-negative-net", "Steel or MindRotPower unavailable");
        }
        catch (Exception ex)
        {
            Check("handdraw-hooks", false, ex.ToString());
        }
    }

    private static void SimulateHandDraw(int cards)
    {
        CombatTracker.Instance.BeginHandDrawAttribution();
        for (int i = 0; i < cards; i++)
            CombatTracker.Instance.OnCardDrawn(true);
    }

    // ── Summon boundary, source resolution, allocation ─────

    private static async Task CheckSummon(CombatState state, Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            var reanimate = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "REANIMATE");
            var bound = ModelDb.AllRelics.FirstOrDefault(r => r.Id.Entry == "BOUND_PHYLACTERY");
            var invoke = ModelDb.AllPowers.FirstOrDefault(p => p.Id.Entry == "SUMMON_NEXT_TURN_POWER");
            Check("summon-models-present", reanimate != null && bound != null && invoke != null,
                $"reanimate={reanimate?.Id.Entry} bound={bound?.Id.Entry} invoke={invoke?.Id.Entry}");
            if (reanimate == null || bound == null || invoke == null) return;

            CombatTracker.Instance.OnCombatStart("probe_summon_basic", "probe", 10);
            await OstyCmd.Summon(ctx, me, 6m, reanimate);
            await OstyCmd.Summon(ctx, me, 32m, bound);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "INVOKE", "card", 1);
            await OstyCmd.Summon(ctx, me, 2m, invoke);
            var data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-basic-values",
                Summoned(data, "REANIMATE") == 6 && Summoned(data, "BOUND_PHYLACTERY") == 32 && Summoned(data, "INVOKE") == 2,
                $"R={Summoned(data, "REANIMATE")} B={Summoned(data, "BOUND_PHYLACTERY")} I={Summoned(data, "INVOKE")}");
            Check("summon-total-40", data.Values.Sum(a => a.PetSummoned) == 40, $"total={data.Values.Sum(a => a.PetSummoned)}");
            Check("summon-maxhp-40", me.Osty != null && (int)me.Osty.MaxHp == 40, $"maxHp={(me.Osty == null ? -1 : (int)me.Osty.MaxHp)}");
            CombatTracker.Instance.OnOstyAbsorbedDamage(5);
            data = CombatTracker.Instance.GetCurrentCombatData();
            Check("absorb-parent-only", Absorbed(data, "OSTY") == 5 && data.Values.Where(a => a.OriginSourceId == "OSTY").Sum(a => a.PetAbsorbed) == 0,
                $"OSTY={Absorbed(data, "OSTY")} child={data.Values.Where(a => a.OriginSourceId == "OSTY").Sum(a => a.PetAbsorbed)}");
            Check("summon-not-defense", new ContributionAccum { PetAbsorbed = 5, PetSummoned = 40 }.TotalDefense == 5,
                "TotalDefense=5");

            // Kill Osty so the revive path has real awaits. The record must
            // appear only once the summon reaches Hook.AfterSummon.
            if (me.Osty != null)
            {
                await CreatureCmd.Kill(me.Osty, force: true);
                CombatTracker.Instance.OnCombatStart("probe_summon_async_revive", "probe", 11);
                int beforeAsync = Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE");
                int beforeTotal = TotalSummoned();
                _afterSummonEntryTotal = -1;
                await OstyCmd.Summon(ctx, me, 4m, reanimate);
                int after = Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE");
                Check("summon-entry-before-record", _afterSummonEntryTotal == beforeTotal,
                    $"entryTotal={_afterSummonEntryTotal} beforeTotal={beforeTotal}");
                Check("summon-record-after-revive", after == beforeAsync + 4 && (int)me.Osty!.MaxHp == 4,
                    $"after={after} expected={beforeAsync + 4} maxHp={(int)me.Osty.MaxHp}");
            }
            else Check("summon-revive-path", false, "me.Osty null");

            // A failure raised at the AfterSummon boundary must not leave a
            // ghost PetSummoned row, and the next summon must still record.
            CombatTracker.Instance.OnCombatStart("probe_summon_failure", "probe", 111);
            int beforeFailure = TotalSummoned();
            bool threw = false;
            _throwAtAfterSummon = true;
            try
            {
                await OstyCmd.Summon(ctx, me, 5m, reanimate);
            }
            catch (Exception ex)
            {
                threw = true;
                GD.Print($"[ReviewFixProbe] injected AfterSummon failure: {ex.GetType().Name}");
            }
            finally
            {
                _throwAtAfterSummon = false;
            }
            Check("summon-failure-propagates", threw, $"threw={threw}");
            Check("summon-failure-no-ghost", TotalSummoned() == beforeFailure,
                $"before={beforeFailure} after={TotalSummoned()}");
            int beforeRecover = Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE");
            await OstyCmd.Summon(ctx, me, 6m, reanimate);
            Check("summon-recovers-after-failure", Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE") == beforeRecover + 6,
                $"R={beforeRecover}->{Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE")}");

            // ModifySummonAmount: +7, zero, and fractional 3.9.
            CombatTracker.Instance.OnCombatStart("probe_summon_modified", "probe", 12);
            _summonOverride = 7m;
            await OstyCmd.Summon(ctx, me, 5m, reanimate);
            _summonOverride = null;
            Check("summon-modified-plus7", Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE") == 7,
                $"R={Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE")}");

            CombatTracker.Instance.OnCombatStart("probe_summon_zero", "probe", 13);
            _summonOverride = 0m;
            await OstyCmd.Summon(ctx, me, 5m, reanimate);
            _summonOverride = null;
            var zeroData = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-zero-no-row", zeroData.Values.Sum(a => a.PetSummoned) == 0,
                $"total={zeroData.Values.Sum(a => a.PetSummoned)} rows={zeroData.Count}");

            // F1: a fractional/zero original request can be raised by a
            // modifier into a successful summon; the pending claim must exist
            // and use the final amount.
            CombatTracker.Instance.OnCombatStart("probe_summon_raise_fraction", "probe", 131);
            _summonOverride = 2.5m;
            await OstyCmd.Summon(ctx, me, 0.5m, reanimate);
            _summonOverride = null;
            Check("summon-raised-fraction", Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE") == 2,
                $"R={Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE")}");

            CombatTracker.Instance.OnCombatStart("probe_summon_raise_zero", "probe", 132);
            _summonOverride = 2m;
            await OstyCmd.Summon(ctx, me, 0m, reanimate);
            _summonOverride = null;
            Check("summon-raised-zero", Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE") == 2,
                $"R={Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE")}");

            CombatTracker.Instance.OnCombatStart("probe_summon_fraction", "probe", 14);
            _summonOverride = 3.9m;
            await OstyCmd.Summon(ctx, me, 5m, reanimate);
            _summonOverride = null;
            Check("summon-fraction-truncates", Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE") == 3,
                $"R={Summoned(CombatTracker.Instance.GetCurrentCombatData(), "REANIMATE")}");

            // Multi-source: 1:2:3 with actual 2 -> 0,1,1; with actual 3 -> 1,1,1 (tie follows source order).
            CombatTracker.Instance.OnCombatStart("probe_summon_multi", "probe", 15);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_A", "card", 1);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_B", "card", 2);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_C", "card", 3);
            await OstyCmd.Summon(ctx, me, 2m, invoke);
            data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-multi-2",
                Summoned(data, "PROBE_SUM_A") == 0 && Summoned(data, "PROBE_SUM_B") == 1 && Summoned(data, "PROBE_SUM_C") == 1,
                $"A={Summoned(data, "PROBE_SUM_A")} B={Summoned(data, "PROBE_SUM_B")} C={Summoned(data, "PROBE_SUM_C")}");

            CombatTracker.Instance.OnCombatStart("probe_summon_multi3", "probe", 16);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_A", "card", 1);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_B", "card", 2);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_C", "card", 3);
            await OstyCmd.Summon(ctx, me, 3m, invoke);
            data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-multi-3",
                Summoned(data, "PROBE_SUM_A") == 1 && Summoned(data, "PROBE_SUM_B") == 1 && Summoned(data, "PROBE_SUM_C") == 1,
                $"A={Summoned(data, "PROBE_SUM_A")} B={Summoned(data, "PROBE_SUM_B")} C={Summoned(data, "PROBE_SUM_C")}");

            // F2: original amount 1, modified to 6, raw weights 1:2:3 must
            // allocate 1/2/3 instead of pre-allocating before the modifier.
            CombatTracker.Instance.OnCombatStart("probe_summon_multi_mod", "probe", 161);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_A", "card", 1);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_B", "card", 2);
            ContributionMap.Instance.RecordPowerSource(invoke.Id.Entry, "PROBE_SUM_C", "card", 3);
            _summonOverride = 6m;
            await OstyCmd.Summon(ctx, me, 1m, invoke);
            _summonOverride = null;
            data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-multi-raw-weights",
                Summoned(data, "PROBE_SUM_A") == 1 && Summoned(data, "PROBE_SUM_B") == 2 && Summoned(data, "PROBE_SUM_C") == 3,
                $"A={Summoned(data, "PROBE_SUM_A")} B={Summoned(data, "PROBE_SUM_B")} C={Summoned(data, "PROBE_SUM_C")}");

            await CheckSicEm(ctx, me);
        }
        catch (Exception ex)
        {
            Check("summon-tests", false, ex.ToString());
        }
    }

    private static async Task CheckSicEm(ThrowingPlayerChoiceContext ctx, Player me)
    {
        try
        {
            var sicCardCanon = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "SIC_EM");
            if (sicCardCanon == null)
            {
                Check("sicem-card-present", false, "SIC_EM missing");
                return;
            }
            var enemy = me.Creature.CombatState.Enemies.FirstOrDefault(e => e.IsAlive);
            if (enemy == null || me.Osty == null)
            {
                Check("sicem-enemy-osty", false, $"enemy={enemy != null} osty={me.Osty != null}");
                return;
            }

            CombatTracker.Instance.OnCombatStart("probe_sicem", "probe", 17);
            var beforeContext = CombatTracker.Instance.CaptureAttributionContext();
            var card = me.Creature.CombatState.CreateCard(sicCardCanon, me);
            await CardPileCmd.AddGeneratedCardsToCombat(new List<CardModel> { card }, PileType.Hand, me);
            _probeAutoPlay = true;
            try
            {
                await CardCmd.AutoPlay(ctx, card, enemy, AutoPlayType.Default, skipCardPileVisuals: true);
            }
            finally
            {
                _probeAutoPlay = false;
            }
            var power = enemy.Powers.FirstOrDefault(p => p.GetType().Name == "SicEmPower");
            Check("sicem-power-applied", power != null, power?.Id.Entry ?? "missing");
            if (power == null) return;

            var debuffSource = ContributionMap.Instance.GetDebuffHeadSource(enemy.GetHashCode(), power.Id.Entry);
            Check("sicem-debuff-source-recorded", debuffSource?.SourceId == "SIC_EM",
                $"debuffSource={debuffSource?.SourceId ?? "null"}");
            GD.Print($"[ReviewFixProbe] sicem context after card: auto={CombatTracker.Instance.ActiveAutoRootId ?? "null"} card={CombatTracker.Instance.ActiveCardId ?? "null"} power={CombatTracker.Instance.ActivePowerId ?? "null"}");
            GD.Print($"[ReviewFixProbe] sicem power amount={power.Amount} id={power.Id.Entry}");

            int beforeCard = Summoned(CombatTracker.Instance.GetCurrentCombatData(), "SIC_EM");
            int beforePower = Summoned(CombatTracker.Instance.GetCurrentCombatData(), "SIC_EM_POWER");
            await power.AfterDamageGiven(ctx, me.Osty, new DamageResult(enemy, default), default, enemy, card);
            var data = CombatTracker.Instance.GetCurrentCombatData();
            Check("sicem-summon-to-card",
                Summoned(data, "SIC_EM") == beforeCard + (int)power.Amount && Summoned(data, "SIC_EM_POWER") == beforePower,
                $"SIC_EM={beforeCard}->{Summoned(data, "SIC_EM")} SIC_EM_POWER={beforePower}->{Summoned(data, "SIC_EM_POWER")} amount={power.Amount}");
            Check("sicem-no-power-row", Summoned(data, "SIC_EM_POWER") == 0, $"SIC_EM_POWER={Summoned(data, "SIC_EM_POWER")}");
        }
        catch (Exception ex)
        {
            Check("sicem-flow", false, ex.ToString());
        }
    }

    // ── Persistence smoke ──────────────────────────────────

    private static void CheckPersistence()
    {
        try
        {
            var accum = new ContributionAccum { SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5, PetSummoned = 40 };
            var clone = accum.Clone();
            Check("clone-fields", clone.PetSummoned == 40 && clone.PetAbsorbed == 5, $"summoned={clone.PetSummoned} absorbed={clone.PetAbsorbed}");
            var toDto = typeof(ContributionPersistence).GetMethod("ToDto", BindingFlags.NonPublic | BindingFlags.Static);
            var fromDto = typeof(ContributionPersistence).GetMethod("FromDto", BindingFlags.NonPublic | BindingFlags.Static);
            if (toDto != null && fromDto != null)
            {
                var dto = toDto.Invoke(null, new object[] { accum })!;
                var prop = dto.GetType().GetProperty("PetSummoned");
                var round = (ContributionAccum?)fromDto.Invoke(null, new[] { dto });
                Check("dto-roundtrip", prop != null && (int)prop.GetValue(dto)! == 40 && round?.PetSummoned == 40,
                    $"dto={prop?.GetValue(dto)} round={round?.PetSummoned}");
            }
            else Check("dto-methods", false, "ToDto/FromDto missing");
        }
        catch (Exception ex)
        {
            Check("persistence-smoke", false, ex.ToString());
        }
    }

    // ── Helpers ────────────────────────────────────────────

    private static int Summoned(IReadOnlyDictionary<string, ContributionAccum> data, string sourceId)
        => data.Values.Where(a => a.SourceId == sourceId && a.OriginSourceId == null).Sum(a => a.PetSummoned);

    private static int TotalSummoned()
        => CombatTracker.Instance.GetCurrentCombatData().Values.Sum(a => a.PetSummoned);

    private static int Absorbed(IReadOnlyDictionary<string, ContributionAccum> data, string sourceId)
        => data.Values.Where(a => a.SourceId == sourceId && a.OriginSourceId == null).Sum(a => a.PetAbsorbed);

    private static int Drawn(string sourceId)
        => CombatTracker.Instance.GetCurrentCombatData().Values
            .Where(a => a.SourceId == sourceId && a.OriginSourceId == null).Sum(a => a.CardsDrawn);

    private static void CollectLabels(Node node, HashSet<string> labels)
    {
        if (node is Label label) labels.Add(label.Text);
        foreach (Node child in node.GetChildren()) CollectLabels(child, labels);
    }

    private static void Finish(SceneTree? tree)
    {
        GD.Print($"[ReviewFixProbe] RESULT {(_fail == 0 ? "PASS" : "FAIL")} pass={_pass} fail={_fail}");
        tree?.Quit(_fail == 0 ? 0 : 1);
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition() && sw.ElapsedMilliseconds < timeoutMs)
            await Task.Delay(50);
        return condition();
    }

    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.AutoPlay))]
    private static class AutoPlayGate
    {
        private static bool Prefix(ref Task __result)
        {
            if (_blockAutoPlay && !_probeAutoPlay)
            {
                __result = Task.CompletedTask;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifySummonAmount))]
    private static class SummonOverridePatch
    {
        private static void Postfix(ref decimal __result)
        {
            if (_summonOverride.HasValue) __result = _summonOverride.Value;
        }
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterSummon))]
    private static class AfterSummonGate
    {
        [HarmonyPriority(Priority.First)]
        private static bool Prefix()
        {
            if (_throwAtAfterSummon)
                throw new InvalidOperationException("probe-injected AfterSummon failure");
            _afterSummonEntryTotal = TotalSummoned();
            return true;
        }
    }
}
