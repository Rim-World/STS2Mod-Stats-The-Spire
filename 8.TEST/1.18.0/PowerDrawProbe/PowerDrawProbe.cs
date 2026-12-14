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
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Nodes;

namespace StatsTheSpire.PowerDrawProbe;

/// <summary>
/// Test-only probe for generic third-party power hook attribution and
/// power-sourced Osty summons. Requires the Watcher mod for RushdownPower.
/// </summary>
[ModInitializer("Initialize")]
public static class PowerDrawProbe
{
    private static int _pass;
    private static int _fail;
    private static bool _started;
    private static bool _blockAutoPlay;
    [ThreadStatic] private static bool _probeAutoPlay;

    public static void Initialize()
    {
        GD.Print("[PowerDrawProbe] initialized");
        try
        {
            var harmony = new Harmony("test.power_draw_probe_1180");
            var gateTarget = AccessTools.Method(typeof(NGame), "IsReleaseGame");
            if (gateTarget != null)
            {
                harmony.Patch(gateTarget,
                    postfix: new HarmonyMethod(AccessTools.Method(typeof(PowerDrawProbe), nameof(ForceReleaseFalse))));
            }
            harmony.PatchAll(typeof(PowerDrawProbe).Assembly);
            GD.Print("[PowerDrawProbe] Harmony patched");
        }
        catch (Exception ex)
        {
            GD.Print($"[PowerDrawProbe] Harmony failed: {ex}");
        }

        try
        {
            var cm = CombatManager.Instance;
            if (cm != null)
            {
                cm.CombatBegan += OnCombatBegan;
                GD.Print("[PowerDrawProbe] CombatBegan subscribed");
            }
            else
            {
                GD.Print("[PowerDrawProbe] CombatManager.Instance null");
            }
        }
        catch (Exception ex)
        {
            GD.Print($"[PowerDrawProbe] subscribe failed: {ex.Message}");
        }
    }

    public static bool ForceReleaseFalse(bool __result) => false;

    private static void Check(string name, bool ok, string detail)
    {
        GD.Print($"[PowerDrawProbe] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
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

            await CheckRushdown(state, me);
            await CheckPowerSourcedSummon(me);
            await CheckRealInvokeCard(state, me);
             await CheckPotionAndMultiSourceSummon(me);

            Finish(tree);
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[PowerDrawProbe] fatal: {ex}");
            Finish(Engine.GetMainLoop() as SceneTree);
        }
    }

    private static async Task CheckRushdown(CombatState state, Player me)
    {
        try
        {
            var rushdown = ModelDb.AllPowers.FirstOrDefault(p => p.GetType().Name == "RushdownPower");
            Check("rushdown-present", rushdown != null, rushdown?.Id.Entry ?? "missing");
            if (rushdown == null) return;

            var hook = rushdown.GetType().GetMethod("AfterCardChangedPiles",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Check("rushdown-hook-present", hook != null, hook?.Name ?? "missing");
            var info = hook == null ? null : Harmony.GetPatchInfo(hook);
            bool patched = info?.Prefixes.Any(p =>
                p.PatchMethod.DeclaringType == typeof(PowerHookContextPatcher)) == true;
            Check("rushdown-generic-hook", patched,
                info == null ? "no patch info" : $"prefixes={info.Prefixes.Count}");

            if (hook == null) return;

            var power = rushdown.ToMutable();
            await PowerCmd.Apply(new ThrowingPlayerChoiceContext(), power, me.Creature, 1m,
                me.Creature, null, silent: true);
            ContributionMap.Instance.RecordPowerSource(power.Id.Entry, "WATCHER_RUSHDOWN", "card", 1);

            var pending = power.GetType().GetField("PendingDraws",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Check("rushdown-pending-field", pending != null, pending?.Name ?? "missing");
            if (pending == null) return;
            pending.SetValue(power, 1);

            var card = me.PlayerCombatState?.DrawPile.Cards.FirstOrDefault();
            if (card == null)
            {
                var canonical = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "WATCHER_STRIKE_P");
                if (canonical == null)
                {
                    Check("rushdown-draw-card", false, "WATCHER_STRIKE_P missing");
                    return;
                }
                card = state.CreateCard(canonical, me);
                await CardPileCmd.AddGeneratedCardsToCombat(
                    new List<CardModel> { card }, PileType.Draw, me);
            }

            int beforeRush = Drawn("WATCHER_RUSHDOWN");
            int beforeUnknown = Drawn("UNTRACKED");
            var task = (Task?)hook.Invoke(power, new object?[] { card, PileType.Play, null });
            if (task != null) await task;

            int afterRush = Drawn("WATCHER_RUSHDOWN");
            int afterUnknown = Drawn("UNTRACKED");
            Check("rushdown-draw-attributed",
                afterRush >= beforeRush + 1 && afterUnknown == beforeUnknown,
                $"rush={beforeRush}->{afterRush} unknown={beforeUnknown}->{afterUnknown}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[PowerDrawProbe] rushdown fatal: {ex}");
        }
    }

    private static async Task CheckPowerSourcedSummon(Player me)
    {
        try
        {
            var summonPower = ModelDb.AllPowers
                .FirstOrDefault(p => p.GetType().Name == "SummonNextTurnPower");
            Check("summon-power-present", summonPower != null, summonPower?.Id.Entry ?? "missing");
            if (summonPower == null) return;

            var power = summonPower.ToMutable();
            ContributionMap.Instance.ClearOstyHpStack();
            ContributionMap.Instance.RecordPowerSource(power.Id.Entry, "INVOKE", "card", 1);

            int before = Pet("INVOKE");
            await OstyCmd.Summon(new ThrowingPlayerChoiceContext(), me, 5m, power);
            CombatTracker.Instance.OnOstyAbsorbedDamage(5);
            int after = Pet("INVOKE");
            int unknown = Pet("unknown");

            Check("summon-power-source", after >= before + 5 && unknown == 0,
                $"invoke={before}->{after} unknown={unknown}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[PowerDrawProbe] summon fatal: {ex}");
        }
    }

    private static async Task CheckRealInvokeCard(CombatState state, Player me)
    {
        try
        {
            var canonical = ModelDb.AllCards.FirstOrDefault(c => c.Id.Entry == "INVOKE");
            Check("invoke-card-present", canonical != null, canonical?.Id.Entry ?? "missing");
            if (canonical == null) return;

            ContributionMap.Instance.Clear();
            ContributionMap.Instance.ClearOstyHpStack();
            var card = state.CreateCard(canonical, me);
            await CardPileCmd.AddGeneratedCardsToCombat(
                new List<CardModel> { card }, PileType.Hand, me);
            _probeAutoPlay = true;
            try
            {
                await CardCmd.AutoPlay(new ThrowingPlayerChoiceContext(), card, null,
                    AutoPlayType.Default, skipCardPileVisuals: true);
            }
            finally
            {
                _probeAutoPlay = false;
            }

            var power = me.Creature.Powers
                .FirstOrDefault(p => p.GetType().Name == "SummonNextTurnPower");
            Check("invoke-power-applied", power != null, power?.Id.Entry ?? "missing");
            if (power == null) return;
            int amount = (int)power.Amount;
            int before = Pet("INVOKE");
            power.AmountOnTurnStart = amount;
            await power.AfterPlayerTurnStart(new ThrowingPlayerChoiceContext(), me);
            CombatTracker.Instance.OnOstyAbsorbedDamage(amount);

            Check("invoke-card-source",
                Pet("INVOKE") == before + amount && Pet("unknown") == 0,
                $"INVOKE={before}->{Pet("INVOKE")} expected=+{amount} unknown={Pet("unknown")}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[PowerDrawProbe] real invoke fatal: {ex}");
        }
    }

    private static async Task CheckPotionAndMultiSourceSummon(Player me)
    {
        try
        {
            var potion = ModelDb.AllPotions.FirstOrDefault();
            Check("potion-present", potion != null, potion?.Id.Entry ?? "missing");
            if (potion != null)
            {
                ContributionMap.Instance.ClearOstyHpStack();
                await OstyCmd.Summon(new ThrowingPlayerChoiceContext(), me, 2m, potion);
                CombatTracker.Instance.OnOstyAbsorbedDamage(2);
                Check("summon-potion-source", Pet(potion.Id.Entry) == 2,
                    $"{potion.Id.Entry}.PetAbsorbed={Pet(potion.Id.Entry)}");
            }

            var summonPower = ModelDb.AllPowers
                .FirstOrDefault(p => p.GetType().Name == "SummonNextTurnPower");
            if (summonPower == null) return;

            ContributionMap.Instance.Clear();
            ContributionMap.Instance.RecordPowerSource(summonPower.Id.Entry, "PROBE_A", "card", 1);
            ContributionMap.Instance.RecordPowerSource(summonPower.Id.Entry, "PROBE_B", "card", 2);
            ContributionMap.Instance.ClearOstyHpStack();
            await OstyCmd.Summon(new ThrowingPlayerChoiceContext(), me, 3m, summonPower.ToMutable());
            CombatTracker.Instance.OnOstyAbsorbedDamage(3);
            Check("summon-multi-source",
                Pet("PROBE_A") + Pet("PROBE_B") == 3 && Pet("unknown") == 0,
                $"A={Pet("PROBE_A")} B={Pet("PROBE_B")} unknown={Pet("unknown")}");
        }
        catch (Exception ex)
        {
            _fail++;
            GD.Print($"[PowerDrawProbe] potion/multi fatal: {ex}");
        }
    }

    private static int Drawn(string sourceId)
        => CombatTracker.Instance.GetCurrentCombatData().TryGetValue(sourceId, out var a)
            ? a.CardsDrawn
            : 0;

    private static int Pet(string sourceId)
        => CombatTracker.Instance.GetCurrentCombatData()
            .TryGetValue(sourceId + "\u0001OSTY", out var a)
            ? a.PetAbsorbed
            : 0;

    private static void Finish(SceneTree? tree)
    {
        GD.Print($"[PowerDrawProbe] RESULT {(_fail == 0 ? "PASS" : "FAIL")} pass={_pass} fail={_fail}");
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

    [HarmonyPatch(typeof(PlayerCmd), nameof(PlayerCmd.EndTurn))]
    private static class EndTurnGate
    {
        private static bool Prefix() => !_blockAutoPlay;
    }
}
