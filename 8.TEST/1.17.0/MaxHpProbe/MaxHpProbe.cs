using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.UI;
using CommunityStats.Util;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.MaxHpProbe;

/// <summary>
/// Test-only probe. On the first combat, performs controlled MaxHp gain/loss
/// operations against the real CombatTracker, then quits after the combat
/// result is flushed so the JSON can be inspected.
/// </summary>
[ModInitializer("Initialize")]
public static class MaxHpProbe
{
    private static SceneTree? _tree;
    private static bool _subscribed;
    private static bool _started;
    private static bool _tested;
    private static bool _quitScheduled;
    private static int _endFrames;
    private static int _pass;
    private static int _fail;

    public static void Initialize()
    {
        GD.Print("[MaxHpProbe] initialized");
        _tree = Engine.GetMainLoop() as SceneTree;
        if (_tree == null)
        {
            GD.Print("[MaxHpProbe] FAIL no SceneTree");
            return;
        }
        _tree.ProcessFrame += TrySubscribe;
    }

    private static void TrySubscribe()
    {
        if (_subscribed) return;
        var cm = CombatManager.Instance;
        if (cm == null) return;
        cm.CombatBegan += OnCombatBegan;
        cm.CombatEnded += OnCombatEnded;
        _subscribed = true;
        GD.Print("[MaxHpProbe] CombatBegan/CombatEnded subscribed");
    }

    private static void OnCombatBegan(CombatState state)
    {
        if (_started) return;
        _started = true;
        TaskHelper.RunSafely(Run(state));
    }

    private static void OnCombatEnded(MegaCrit.Sts2.Core.Rooms.CombatRoom room)
    {
        if (!_tested || _quitScheduled) return;
        _quitScheduled = true;
        GD.Print("[MaxHpProbe] combat ended; waiting for contribution flush");
        _tree!.ProcessFrame += Countdown;
    }

    private static void Countdown()
    {
        _endFrames++;
        if (_endFrames < 180) return;
        GD.Print($"[MaxHpProbe] RESULT PASS={_pass} FAIL={_fail}; quitting");
        _tree!.Quit(_fail == 0 ? 0 : 1);
    }

    private static async Task Run(CombatState state)
    {
        try
        {
            var me = LocalContext.GetMe(state.Players);
            if (me?.Creature == null)
            {
                Fail("player", "LocalContext.GetMe returned null");
                FinishFail();
                return;
            }

            if (!await WaitUntil(() => me.PlayerCombatState?.Phase == PlayerTurnPhase.Play, 30000))
            {
                Fail("play-phase", $"phase={me.PlayerCombatState?.Phase}");
                FinishFail();
                return;
            }

            var creature = me.Creature;
            var tracker = CombatTracker.Instance;

            // Gain: MaxHp +5 always heals +5. Both HpHealed and MaxHpGained
            // must record 5; the internal Heal must not double-count.
            creature.SetCurrentHpInternal(creature.MaxHp);
            int hpBeforeGain = creature.CurrentHp;
            int maxBeforeGain = creature.MaxHp;
            tracker.SetActiveRelic("PEAR");
            await CreatureCmd.GainMaxHp(creature, 5m);
            tracker.ClearActiveRelic();
            GD.Print($"[MaxHpProbe] gain hp={hpBeforeGain}->{creature.CurrentHp} max={maxBeforeGain}->{creature.MaxHp}");
            Check("gain-current-hp", creature.CurrentHp == hpBeforeGain + 5, $"current={creature.CurrentHp}");
            Check("gain-max-hp", creature.MaxHp == maxBeforeGain + 5, $"max={creature.MaxHp}");
            Check("gain-PEAR", "PEAR", 5, 5, 0);

            // Loss without current-HP overflow: 20 HP below the cap, -5 MaxHp.
            int maxBeforeLoss = creature.MaxHp;
            creature.SetCurrentHpInternal(creature.MaxHp - 20);
            int hpBeforeLoss = creature.CurrentHp;
            tracker.SetActiveRelic("SERE_TALON");
            await LoseMaxHpCompat(new ThrowingPlayerChoiceContext(), creature, 5m);
            tracker.ClearActiveRelic();
            GD.Print($"[MaxHpProbe] loss-no-overflow hp={hpBeforeLoss}->{creature.CurrentHp} max={maxBeforeLoss}->{creature.MaxHp}");
            Check("loss-no-overflow-current", creature.CurrentHp == hpBeforeLoss, $"current={creature.CurrentHp}");
            Check("loss-no-overflow-max", creature.MaxHp == maxBeforeLoss - 5, $"max={creature.MaxHp}");
            Check("loss-SERE_TALON", "SERE_TALON", 0, 0, 5);

            // Loss with current-HP overflow: at cap, -3 MaxHp also removes
            // 3 current HP. MaxHpLost still records only the max-HP delta.
            int maxBeforeOverflow = creature.MaxHp;
            creature.SetCurrentHpInternal(creature.MaxHp);
            int hpBeforeOverflow = creature.CurrentHp;
            tracker.SetActiveRelic("SERE_TALON");
            await LoseMaxHpCompat(new ThrowingPlayerChoiceContext(), creature, 3m);
            tracker.ClearActiveRelic();
            GD.Print($"[MaxHpProbe] loss-overflow hp={hpBeforeOverflow}->{creature.CurrentHp} max={maxBeforeOverflow}->{creature.MaxHp}");
            Check("loss-overflow-current", creature.CurrentHp == hpBeforeOverflow - 3, $"current={creature.CurrentHp}");
            Check("loss-overflow-max", creature.MaxHp == maxBeforeOverflow - 3, $"max={creature.MaxHp}");
            Check("loss-SERE_TALON-total", "SERE_TALON", 0, 0, 8);
 
            CheckChart();
            CheckOldJson();
            GD.Print($"[MaxHpProbe] RESULT PASS={_pass} FAIL={_fail}");
            _tested = true;
        }
        catch (Exception ex)
        {
            Fail("exception", ex.ToString());
            FinishFail();
        }
    }

    private static async Task LoseMaxHpCompat(PlayerChoiceContext ctx, Creature creature, decimal amount)
    {
        var methods = typeof(CreatureCmd).GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m.Name == "LoseMaxHp" && m.GetParameters().Length == 4)
            .ToList();
        foreach (var method in methods)
        {
            var ps = method.GetParameters();
            object? last = ps[3].ParameterType == typeof(bool) ? false : null;
            try
            {
                if (method.Invoke(null, new object?[] { ctx, creature, amount, last }) is Task task)
                {
                    await task;
                    return;
                }
            }
            catch (TargetInvocationException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }
        throw new MissingMethodException("CreatureCmd.LoseMaxHp(4-param)");
    }

    private static void Check(string name, string sourceId, int heal, int gain, int loss)
    {
        var accum = CombatTracker.Instance.GetCurrentCombatData().Values
            .FirstOrDefault(a => a.SourceId == sourceId);
        if (accum == null)
        {
            Fail(name, $"source {sourceId} missing");
            return;
        }
        bool ok = accum.HpHealed == heal
               && accum.MaxHpGained == gain
               && accum.MaxHpLost == loss;
        var detail = $"heal={accum.HpHealed}/{heal} gain={accum.MaxHpGained}/{gain} loss={accum.MaxHpLost}/{loss}";
        if (ok) Pass(name, detail); else Fail(name, detail);
    }

    private static void Check(string name, bool condition, string detail)
    {
        if (condition) Pass(name, detail); else Fail(name, detail);
    }

    private static void CheckOldJson()
    {
        var old = ContributionPersistence.LoadRunSummary(new RunIdentity(1796914502, "NJLTGS0SVTQA"));
        Check("old-json-loaded", old != null && old.Count > 0, $"count={old?.Count}");
        if (old == null) return;
        bool zeroNewFields = old.Values.All(a => a.MaxHpGained == 0 && a.MaxHpLost == 0);
        Check("old-json-defaults", zeroNewFields, "max HP fields default to 0");
    }

    private static void CheckChart()
    {
        var data = new System.Collections.Generic.Dictionary<string, ContributionAccum>
        {
            ["PEAR"] = new() { SourceId = "PEAR", SourceType = "relic", MaxHpGained = 5 },
            ["SERE_TALON"] = new() { SourceId = "SERE_TALON", SourceType = "relic", MaxHpLost = 8 },
            ["FEED"] = new() { SourceId = "FEED", SourceType = "card", MaxHpGained = 2, MaxHpLost = 1 },
        };
        var chart = ContributionChart.Create(data, "probe", isRunLevel: true);
        var labels = new System.Collections.Generic.HashSet<string>();
        CollectLabels(chart, labels);
        Check("chart-header", labels.Contains(CommunityStats.Config.L.Get("chart.max_hp")),
            $"header={CommunityStats.Config.L.Get("chart.max_hp")}");
        Check("chart-gain", labels.Contains("+5"), "value +5");
        Check("chart-loss", labels.Contains("-8"), "value -8");
        Check("chart-mixed", labels.Contains("+2 / -1"), "value +2 / -1");
        chart.Free();
    }

    private static void CollectLabels(Node node, System.Collections.Generic.HashSet<string> labels)
    {
        if (node is Label label) labels.Add(label.Text);
        foreach (var child in node.GetChildren())
            if (child is Node nested) CollectLabels(nested, labels);
    }

    private static void Pass(string name, string detail)
    {
        _pass++;
        GD.Print($"[MaxHpProbe] PASS {name}: {detail}");
    }

    private static void Fail(string name, string detail)
    {
        _fail++;
        GD.Print($"[MaxHpProbe] FAIL {name}: {detail}");
    }

    private static void FinishFail()
    {
        _tested = true;
        _tree?.Quit(1);
    }

    private static async Task<bool> WaitUntil(Func<bool> condition, int timeoutMs)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (condition()) return true;
            await Task.Delay(100);
        }
        return false;
    }
}
