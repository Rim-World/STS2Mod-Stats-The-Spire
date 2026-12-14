using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.Config;
using CommunityStats.UI;
using CommunityStats.Util;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace StatsTheSpire.OstySummonProbe;

/// <summary>
/// Test-only probe for RQ-049. It uses the first combat to exercise the
/// real OstyCmd.Summon patch, then checks persisted old data and chart views.
/// </summary>
[ModInitializer("Initialize")]
public static class OstySummonProbe
{
    private static int _pass;
    private static int _fail;
    private static bool _started;
    private static bool _blockAutoPlay;
    [ThreadStatic] private static bool _probeAutoPlay;

    public static void Initialize()
    {
        GD.Print("[OstySummonProbe] initialized");
        try
        {
            var harmony = new Harmony("test.osty_summon_probe_1190");
            var gateTarget = AccessTools.Method(typeof(NGame), "IsReleaseGame");
            if (gateTarget != null)
            {
                harmony.Patch(gateTarget,
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(OstySummonProbe), nameof(ForceReleaseFalse))));
            }
            harmony.PatchAll(typeof(OstySummonProbe).Assembly);
            GD.Print("[OstySummonProbe] Harmony patched");
        }
        catch (Exception ex)
        {
            GD.Print($"[OstySummonProbe] Harmony failed: {ex}");
        }

        try
        {
            var cm = CombatManager.Instance;
            if (cm != null)
            {
                cm.CombatBegan += OnCombatBegan;
                GD.Print("[OstySummonProbe] CombatBegan subscribed");
            }
            else
            {
                GD.Print("[OstySummonProbe] CombatManager.Instance null");
            }
        }
        catch (Exception ex)
        {
            GD.Print($"[OstySummonProbe] subscribe failed: {ex.Message}");
        }
    }

    public static bool ForceReleaseFalse(bool __result) => false;

    private static void Check(string name, bool ok, string detail)
    {
        GD.Print($"[OstySummonProbe] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
        if (ok) _pass++; else _fail++;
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

            await CheckRealSummon(me);
            await CheckMultiSourceSummon(me);
            await CheckPotionSummon(me);
            CheckDataAndPersistence();
            CheckCharts();

            Finish(tree);
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] fatal: {ex}");
            Finish(Engine.GetMainLoop() as SceneTree);
        }
    }

    private static async Task CheckRealSummon(Player me)
    {
        try
        {
            var ctx = new ThrowingPlayerChoiceContext();
            CombatTracker.Instance.OnCombatStart("osty_probe", "probe", 1);
            ContributionMap.Instance.Clear();

            var reanimate = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "REANIMATE");
            var relic = ModelDb.AllRelics.FirstOrDefault(r => r.Id.Entry == "BOUND_PHYLACTERY");
            var power = ModelDb.AllPowers.FirstOrDefault(p => p.Id.Entry == "SUMMON_NEXT_TURN_POWER");
            Check("models-present", reanimate != null && relic != null && power != null,
                $"reanimate={reanimate?.Id.Entry} relic={relic?.Id.Entry} power={power?.Id.Entry}");
            if (reanimate == null || relic == null || power == null) return;

            await OstyCmd.Summon(ctx, me, 6m, reanimate);
            await OstyCmd.Summon(ctx, me, 32m, relic);
            ContributionMap.Instance.RecordPowerSource(power.Id.Entry, "INVOKE", "card", 1);
            await OstyCmd.Summon(ctx, me, 2m, power);

            var data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-reanimate", Summoned(data, "REANIMATE") == 6,
                $"{Summoned(data, "REANIMATE")}");
            Check("summon-bound-phylactery", Summoned(data, "BOUND_PHYLACTERY") == 32,
                $"{Summoned(data, "BOUND_PHYLACTERY")}");
            Check("summon-invoke", Summoned(data, "INVOKE") == 2,
                $"{Summoned(data, "INVOKE")}");
            Check("summon-total-40",
                Summoned(data, "REANIMATE") + Summoned(data, "BOUND_PHYLACTERY") + Summoned(data, "INVOKE") == 40,
                "6+32+2");

            CombatTracker.Instance.OnOstyAbsorbedDamage(5);
            data = CombatTracker.Instance.GetCurrentCombatData();
            Check("absorb-parent-5", Absorbed(data, "OSTY") == 5, $"{Absorbed(data, "OSTY")}");
            Check("absorb-no-child",
                data.Values.Where(a => a.OriginSourceId == "OSTY").Sum(a => a.PetAbsorbed) == 0,
                $"childAbsorbed={data.Values.Where(a => a.OriginSourceId == "OSTY").Sum(a => a.PetAbsorbed)}");
            Check("summon-does-not-enter-defense",
                new ContributionAccum { PetAbsorbed = 5, PetSummoned = 40 }.TotalDefense == 5,
                "TotalDefense=5");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] real summon fatal: {ex}");
        }
    }

    private static async Task CheckMultiSourceSummon(Player me)
    {
        try
        {
            var power = ModelDb.AllPowers.FirstOrDefault(p => p.Id.Entry == "SUMMON_NEXT_TURN_POWER");
            if (power == null)
            {
                Check("multi-source-model", false, "SUMMON_NEXT_TURN_POWER missing");
                return;
            }

            CombatTracker.Instance.OnCombatStart("osty_probe_multi", "probe", 2);
            ContributionMap.Instance.Clear();
            ContributionMap.Instance.RecordPowerSource(power.Id.Entry, "PROBE_A", "card", 1);
            ContributionMap.Instance.RecordPowerSource(power.Id.Entry, "PROBE_B", "card", 2);
            await OstyCmd.Summon(new ThrowingPlayerChoiceContext(), me, 3m, power);

            var data = CombatTracker.Instance.GetCurrentCombatData();
            int a = Summoned(data, "PROBE_A");
            int b = Summoned(data, "PROBE_B");
            Check("multi-source-sum", a + b == 3 && a > 0 && b > 0,
                $"A={a} B={b}");
            Check("multi-source-unknown-zero", Summoned(data, "unknown") == 0,
                $"{Summoned(data, "unknown")}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] multi-source fatal: {ex}");
        }
    }

    private static async Task CheckPotionSummon(Player me)
    {
        try
        {
            var potion = ModelDb.AllPotions.FirstOrDefault(p => p.Id.Entry == "BONE_BREW")
                         ?? ModelDb.AllPotions.FirstOrDefault();
            Check("potion-model-present", potion != null, potion?.Id.Entry ?? "missing");
            if (potion == null) return;

            CombatTracker.Instance.OnCombatStart("osty_probe_potion", "probe", 3);
            ContributionMap.Instance.Clear();
            await OstyCmd.Summon(new ThrowingPlayerChoiceContext(), me, 4m, potion);
            var data = CombatTracker.Instance.GetCurrentCombatData();
            Check("summon-potion-source", Summoned(data, potion.Id.Entry) == 4,
                $"{potion.Id.Entry}.PetSummoned={Summoned(data, potion.Id.Entry)}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] potion fatal: {ex}");
        }
    }

    private static void CheckDataAndPersistence()
    {
        try
        {
            var accum = new ContributionAccum
            {
                SourceId = "OSTY",
                SourceType = "pet",
                PetAbsorbed = 5,
                PetSummoned = 40,
            };
            var clone = accum.Clone();
            Check("clone-pet-summoned", clone.PetSummoned == 40 && clone.PetAbsorbed == 5,
                $"summoned={clone.PetSummoned} absorbed={clone.PetAbsorbed}");

            var toDto = typeof(ContributionPersistence).GetMethod(
                "ToDto", BindingFlags.NonPublic | BindingFlags.Static);
            var fromDto = typeof(ContributionPersistence).GetMethod(
                "FromDto", BindingFlags.NonPublic | BindingFlags.Static);
            Check("dto-methods", toDto != null && fromDto != null, "ToDto/FromDto");
            if (toDto != null && fromDto != null)
            {
                var dto = toDto.Invoke(null, new object[] { accum })!;
                var prop = dto.GetType().GetProperty("PetSummoned");
                int dtoValue = prop == null ? -1 : (int)prop.GetValue(dto)!;
                var round = (ContributionAccum?)fromDto.Invoke(null, new[] { dto });
                Check("dto-roundtrip", dtoValue == 40 && round?.PetSummoned == 40,
                    $"dto={dtoValue} round={round?.PetSummoned}");
            }

            var agg = new RunContributionAggregator();
            var combat = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum
                {
                    SourceId = "OSTY", SourceType = "pet", PetSummoned = 40, PetAbsorbed = 5,
                },
            };
            agg.AddCombat("probe", "probe", 1, 0, 1, false, combat);
            Check("aggregator-add-combat", agg.RunTotals["OSTY"].PetSummoned == 40,
                $"{agg.RunTotals["OSTY"].PetSummoned}");
            var disk = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum
                {
                    SourceId = "OSTY", SourceType = "pet", PetSummoned = 12,
                },
            };
            agg.MergeMaxFrom(disk);
            Check("aggregator-merge-max", agg.RunTotals["OSTY"].PetSummoned == 40,
                $"{agg.RunTotals["OSTY"].PetSummoned}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] data fatal: {ex}");
        }
    }

    private static void CheckCharts()
    {
        try
        {
            var newData = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum { SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5 },
                ["BOUND_PHYLACTERY"] = new ContributionAccum { SourceId = "BOUND_PHYLACTERY", SourceType = "relic", PetSummoned = 32 },
                ["REANIMATE"] = new ContributionAccum { SourceId = "REANIMATE", SourceType = "card", PetSummoned = 6 },
                ["INVOKE"] = new ContributionAccum { SourceId = "INVOKE", SourceType = "card", PetSummoned = 2 },
            };
            var chart = ContributionChart.Create(newData, "probe");
            var labels = new HashSet<string>();
            CollectLabels(chart, labels);
            Check("chart-summon-header", labels.Contains(L.Get("chart.summon")), L.Get("chart.summon"));
            Check("chart-summon-values",
                labels.Contains("32  (80.0%)") && labels.Contains("6  (15.0%)") && labels.Contains("2  (5.0%)"),
                "32/6/2 percentages");
            var old = ContributionPersistence.LoadRunSummary(
                new RunIdentity(1797264463, "J4S1MUWK16WK"));
            Check("old-run-loaded", old != null && old.Count > 0, $"count={old?.Count}");
            if (old == null) { chart.Free(); return; }

            var viewMethod = typeof(ContributionChart).GetMethod(
                "BuildDefenseDisplayView", BindingFlags.NonPublic | BindingFlags.Static);
            Check("old-view-method", viewMethod != null, viewMethod?.Name ?? "missing");
            if (viewMethod != null)
            {
                var view = (IReadOnlyDictionary<string, ContributionAccum>)viewMethod.Invoke(null, new object[] { old })!;
                var parent = view.Values.FirstOrDefault(a => a.SourceId == "OSTY" && a.OriginSourceId == null);
                var child = view.Values.FirstOrDefault(a => a.SourceId == "REANIMATE" && a.OriginSourceId == "OSTY");
                Check("old-json-parent-total", parent?.PetAbsorbed == 5, $"{parent?.PetAbsorbed}");
                Check("old-json-child-zero", child == null || child.PetAbsorbed == 0, $"{child?.PetAbsorbed}");

                var mixed = new Dictionary<string, ContributionAccum>
                {
                    ["OSTY"] = new ContributionAccum
                    {
                        SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5,
                    },
                    ["REANIMATE_MIXED"] = new ContributionAccum
                    {
                        SourceId = "REANIMATE", SourceType = "card",
                        OriginSourceId = "OSTY", PetAbsorbed = 5,
                    },
                };
                var mixedView = (IReadOnlyDictionary<string, ContributionAccum>)viewMethod.Invoke(null, new object[] { mixed })!;
                var mixedParent = mixedView.Values.FirstOrDefault(a => a.SourceId == "OSTY" && a.OriginSourceId == null);
                var mixedChild = mixedView.Values.FirstOrDefault(a => a.SourceId == "REANIMATE" && a.OriginSourceId == "OSTY");
                Check("old-mixed-parent-sum", mixedParent?.PetAbsorbed == 10, $"{mixedParent?.PetAbsorbed}");
                Check("old-mixed-child-zero", mixedChild == null || mixedChild.PetAbsorbed == 0, $"{mixedChild?.PetAbsorbed}");
            }
            var oldChart = ContributionChart.Create(old, "old");
            var oldLabels = new HashSet<string>();
            CollectLabels(oldChart, oldLabels);
            Check("old-chart-no-summon-header", !oldLabels.Contains(L.Get("chart.summon")), "no summon section");
            oldChart.Free();
            chart.Free();
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[OstySummonProbe] chart fatal: {ex}");
        }
    }

    private static int Summoned(IReadOnlyDictionary<string, ContributionAccum> data, string sourceId)
        => data.Values.Where(a => a.SourceId == sourceId && a.OriginSourceId == null)
            .Sum(a => a.PetSummoned);

    private static int Absorbed(IReadOnlyDictionary<string, ContributionAccum> data, string sourceId)
        => data.Values.Where(a => a.SourceId == sourceId && a.OriginSourceId == null)
            .Sum(a => a.PetAbsorbed);

    private static void CollectLabels(Node node, HashSet<string> labels)
    {
        if (node is Label label) labels.Add(label.Text);
        foreach (Node child in node.GetChildren()) CollectLabels(child, labels);
    }

    private static void Finish(SceneTree? tree)
    {
        GD.Print($"[OstySummonProbe] RESULT {(_fail == 0 ? "PASS" : "FAIL")} pass={_pass} fail={_fail}");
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
}
