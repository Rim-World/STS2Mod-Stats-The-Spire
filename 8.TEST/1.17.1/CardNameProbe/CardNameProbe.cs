using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.UI;
using CommunityStats.Util;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.CardNameProbe;

/// <summary>
/// Test-only probe for card source names. It checks every game card, then
/// separately checks event, colorless, and Ancient-rarity cards.
/// </summary>
[ModInitializer("Initialize")]
public static class CardNameProbe
{
    private static bool _started;

    public static void Initialize()
    {
        GD.Print("[CardNameProbe] initialized");
        Callable.From(Run).CallDeferred();
    }

    private static async void Run()
    {
        if (_started) return;
        _started = true;

        var tree = Engine.GetMainLoop() as SceneTree;
        if (tree == null)
        {
            GD.Print("[CardNameProbe] FAIL: SceneTree missing");
            return;
        }

        try
        {
            for (int i = 0; i < 5; i++)
                await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);

            // Other installed mods add cards with their own IDs. This probe
            // checks the game's cards only; third-party cards follow their
            // own localization contracts.
            var all = ModelDb.AllCards
                .Where(c => c.GetType().Assembly == typeof(ModelDb).Assembly)
                .ToList();
            var eventCards = all.Where(c => c.Rarity == CardRarity.Event || c.Pool is EventCardPool).ToList();
            var ancientCards = all.Where(c => c.Rarity == CardRarity.Ancient).ToList();
            var colorlessCards = all.Where(c => c.Pool.IsColorless).ToList();

            int fail = 0;
            fail += CheckGroup("all", all);
            fail += CheckGroup("event", eventCards);
            fail += CheckGroup("colorless", colorlessCards);
            fail += CheckGroup("ancient", ancientCards);

            string dingy = NameLookup.Card("DINGY_DAGGER");
            string expected = new LocString("cards", "DINGY_DAGGER.title.dingy").GetFormattedText();
            bool dingyOk = !string.IsNullOrEmpty(dingy)
                && dingy != "DINGY_DAGGER"
                && dingy == expected;
            if (!dingyOk) fail++;
            GD.Print($"[CardNameProbe] {(dingyOk ? "PASS" : "FAIL")} DINGY_DAGGER name=[{dingy}] expected=[{expected}]");
 
            var chart = ContributionChart.Create(new Dictionary<string, ContributionAccum>
            {
                ["DINGY_DAGGER"] = new ContributionAccum
                {
                    SourceId = "DINGY_DAGGER",
                    SourceType = "card",
                    TimesPlayed = 1,
                    DirectDamage = 7,
                },
            }, "CARD_NAME_PROBE", isRunLevel: true);
            bool chartOk = HasLabel(chart, dingy);
            if (!chartOk) fail++;
            GD.Print($"[CardNameProbe] {(chartOk ? "PASS" : "FAIL")} chart label expected=[{dingy}]");
            chart.Free();
 
            GD.Print($"[CardNameProbe] counts all={all.Count} event={eventCards.Count} colorless={colorlessCards.Count} ancient={ancientCards.Count} fail={fail}");
            GD.Print($"[CardNameProbe] RESULT {(fail == 0 ? "PASS" : "FAIL")}");
            tree.Quit(fail == 0 ? 0 : 1);
        }
        catch (Exception ex)
        {
            GD.Print($"[CardNameProbe] FAIL exception: {ex}");
            tree.Quit(1);
        }
    }

    private static int CheckGroup(string label, IReadOnlyList<CardModel> cards)
    {
        int fail = 0;
        foreach (var card in cards)
        {
            string id = card.Id.Entry;
            string name;
            try { name = NameLookup.Card(id); }
            catch (Exception ex)
            {
                GD.Print($"[CardNameProbe] FAIL {label} {id}: {ex.Message}");
                fail++;
                continue;
            }

            if (string.IsNullOrEmpty(name) || name == id)
            {
                GD.Print($"[CardNameProbe] FAIL {label} {id}: raw=[{name}]");
                fail++;
            }
        }
        GD.Print($"[CardNameProbe] {label} checked={cards.Count} fail={fail}");
        return fail;
    }

    private static bool HasLabel(Node root, string text)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is Label label && label.Text == text) return true;
            if (HasLabel(child, text)) return true;
        }
        return false;
    }
}
