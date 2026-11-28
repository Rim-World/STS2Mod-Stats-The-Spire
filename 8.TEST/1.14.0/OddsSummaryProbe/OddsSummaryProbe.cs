using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using CommunityStats.Config;
using CommunityStats.UI;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.OddsSummaryProbe;

/// <summary>
/// Test-only probe for the 1.14.0 compact odds summary. It creates the real
/// indicators, checks the summary labels, the rare-card icon, and the compact
/// card-table spacing.
/// </summary>
[ModInitializer("Initialize")]
public static class OddsSummaryProbe
{
    private static int _frames;
    private static bool _ran;

    public static void Initialize()
    {
        var tree = Engine.GetMainLoop() as SceneTree;
        if (tree == null) return;
        tree.ProcessFrame += () =>
        {
            _frames++;
            if (_ran || _frames < 300) return;
            _ran = true;
            try
            {
                _ = RunAsync(tree);
            }
            catch (Exception ex)
            {
                GD.Print($"[OddsSummaryProbe] FATAL {ex}");
                tree.Quit(1);
            }
        };
    }

    private static async Task RunAsync(SceneTree tree)
    {
        bool pass = true;
        CardDropOddsIndicator? card = null;
        PotionOddsIndicator? potion = null;
        try
        {
            card = CardDropOddsIndicator.Create();
            card.Position = new Vector2(100, 100);
            tree.Root.AddChild(card);
            await Frames(tree, 2);
            card.UpdateOffset(-0.045f);
            await Frames(tree, 1);

            var buildOdds = typeof(CardDropOddsIndicator).GetMethod(
                "BuildOdds", BindingFlags.Instance | BindingFlags.NonPublic);
            var snapshot = buildOdds?.Invoke(card, null);
            if (snapshot != null)
            {
                var snapshotType = snapshot.GetType();
                var regular = snapshotType.GetProperty("Regular")?.GetValue(snapshot);
                var elite = snapshotType.GetProperty("Elite")?.GetValue(snapshot);
                GD.Print($"[OddsSummaryProbe] snapshot group={snapshotType.GetProperty("GroupSize")?.GetValue(snapshot)} " +
                    $"regularCards={regular?.GetType().GetProperty("CardCount")?.GetValue(regular)} " +
                    $"eliteCards={elite?.GetType().GetProperty("CardCount")?.GetValue(elite)} " +
                    $"regularBase={MegaCrit.Sts2.Core.Odds.CardRarityOdds.RegularRareOdds} " +
                    $"eliteBase={MegaCrit.Sts2.Core.Odds.CardRarityOdds.EliteRareOdds}");
                var offsetField = typeof(CardDropOddsIndicator).GetField(
                    "_currentOffset", BindingFlags.Instance | BindingFlags.NonPublic);
                GD.Print($"[OddsSummaryProbe] currentOffset={offsetField?.GetValue(card)}");
                var direct = CommunityStats.Util.CardRewardGroupOdds.Calculate(
                    new[]
                    {
                        CommunityStats.Util.CardRewardRollProfile.OffsetRoll(0.03, 0.37, 0.01),
                        CommunityStats.Util.CardRewardRollProfile.OffsetRoll(0.03, 0.37, 0.01),
                        CommunityStats.Util.CardRewardRollProfile.OffsetRoll(0.03, 0.37, 0.01),
                    },
                    -0.045, CommunityStats.Util.CardRewardRarityMask.All, -0.05, 0.4);
                GD.Print($"[OddsSummaryProbe] direct={string.Join(",", direct.RareCountProbabilities.Select(p => p.ToString("F4")))} atLeast={direct.AtLeastOneRare:F4}");
                var split = typeof(CommunityStats.Util.CardRewardGroupOdds).GetMethod(
                    "Split", BindingFlags.Static | BindingFlags.NonPublic);
                var splitResult = split?.Invoke(null, new object[] { 0.03, 0.37, -0.045 });
                GD.Print($"[OddsSummaryProbe] split={splitResult}");
                for (int n = 1; n <= 3; n++)
                {
                    var profiles = Enumerable.Range(0, n)
                        .Select(_ => CommunityStats.Util.CardRewardRollProfile.OffsetRoll(0.03, 0.37, 0.01))
                        .ToArray();
                    var r = CommunityStats.Util.CardRewardGroupOdds.Calculate(
                        profiles, -0.045, CommunityStats.Util.CardRewardRarityMask.All, -0.05, 0.4);
                    GD.Print($"[OddsSummaryProbe] n={n} atLeast={r.AtLeastOneRare:F4} dist={string.Join(",", r.RareCountProbabilities.Select(p => p.ToString("F4")))}");
                }
            }

            var iconPath = FindTexturePath(card);
            bool rareIcon = iconPath.Contains("reward_icon_rare", StringComparison.OrdinalIgnoreCase);
            GD.Print($"[OddsSummaryProbe] cardIcon={iconPath}");
            pass &= rareIcon;

            var cardSummary = CollectLabels(card);
            Print("card", cardSummary);
            bool cardSummaryOk =
                cardSummary.Any(t => t.StartsWith(L.Get("odds.regular_short") + " ", StringComparison.Ordinal) && t.Contains('%')) &&
                cardSummary.Any(t => t.StartsWith(L.Get("odds.elite_short") + " ", StringComparison.Ordinal) && t.Contains('%'));
            GD.Print($"[OddsSummaryProbe] cardSummary={cardSummaryOk}");
            pass &= cardSummaryOk;

            var show = typeof(CardDropOddsIndicator).GetMethod(
                "ShowHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var panelField = typeof(CardDropOddsIndicator).GetField(
                "_hoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            if (show == null || panelField == null)
            {
                GD.Print("[OddsSummaryProbe] cardPanelAccess=False");
                pass = false;
            }
            else
            {
                show.Invoke(card, null);
                await Frames(tree, 2);
                var panel = panelField.GetValue(card) as InfoModPanel;
                var panelLabels = CollectLabels(panel);
                Print("cardPanel", panelLabels);
                bool tableOk = panel != null
                    && panelLabels.Contains(L.Get("carddrop.title"))
                    && panelLabels.Contains(L.Get("carddrop.at_least_one"))
                    && panelLabels.Contains(L.Get("carddrop.extra_groups_note"));
                var content = panel?.GetNodeOrNull<VBoxContainer>("Content");
                int separation = content?.GetThemeConstant("separation") ?? -1;
                var note = FindLabel(panel, L.Get("carddrop.extra_groups_note"));
                bool noteWraps = note?.AutowrapMode != TextServer.AutowrapMode.Off;
                GD.Print($"[OddsSummaryProbe] cardPanel={tableOk} separation={separation} noteWraps={noteWraps} size={panel?.Size}");
                pass &= tableOk && separation == 1 && noteWraps;
                await Frames(tree, 2);
                SaveScreenshot(tree, "odds-card-panel.png");
                var hide = typeof(CardDropOddsIndicator).GetMethod(
                    "HideHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
                hide?.Invoke(card, null);
                card.Visible = false;
            }

            potion = PotionOddsIndicator.Create();
            potion.Position = new Vector2(100, 100);
            tree.Root.AddChild(potion);
            potion.UpdateOdds(-0.10f);
            await Frames(tree, 1);
            var potionLabels = CollectLabels(potion);
            Print("potion", potionLabels);
            bool potionOk =
                potionLabels.Contains($"{L.Get("odds.regular_short")} 0.0%") &&
                potionLabels.Contains($"{L.Get("odds.elite_short")} 2.5%");
            GD.Print($"[OddsSummaryProbe] potionSummary={potionOk}");
            pass &= potionOk;

            potion.UpdateOdds(-0.10f, forced: true);
            await Frames(tree, 1);
            var forcedLabels = CollectLabels(potion);
            bool forcedOk =
                forcedLabels.Contains($"{L.Get("odds.regular_short")} 100.0%") &&
                forcedLabels.Contains($"{L.Get("odds.elite_short")} 100.0%");
            GD.Print($"[OddsSummaryProbe] potionForced={forcedOk}");
            pass &= forcedOk;

            var potionShow = typeof(PotionOddsIndicator).GetMethod(
                "ShowHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var potionPanelField = typeof(PotionOddsIndicator).GetField(
                "_hoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            if (potionShow == null || potionPanelField == null)
            {
                GD.Print("[OddsSummaryProbe] potionPanelAccess=False");
                pass = false;
            }
            else
            {
                potionShow.Invoke(potion, null);
                await Frames(tree, 1);
                var panel = potionPanelField.GetValue(potion) as InfoModPanel;
                var labels = CollectLabels(panel);
                Print("potionPanel", labels);
                bool detailsOk = panel != null
                    && labels.Contains(L.Get("potion.regular"))
                    && labels.Contains(L.Get("potion.elite"));
                GD.Print($"[OddsSummaryProbe] potionPanel={detailsOk}");
                pass &= detailsOk;
                await Frames(tree, 2);
                SaveScreenshot(tree, "odds-potion-panel.png");
            }

            GD.Print($"[OddsSummaryProbe] RESULT {(pass ? "PASS" : "FAIL")}");
        }
        catch (Exception ex)
        {
            GD.Print($"[OddsSummaryProbe] FAIL {ex}");
            pass = false;
        }
        finally
        {
            try { card?.QueueFree(); } catch { }
            try { potion?.QueueFree(); } catch { }
            tree.Quit(pass ? 0 : 1);
        }
    }

    private static string FindTexturePath(Node root)
    {
        foreach (var node in root.FindChildren("*", "TextureRect", true, false))
        {
            if (node is TextureRect texture && texture.Texture != null)
                return texture.Texture.ResourcePath;
        }
        return "";
    }

    private static Label? FindLabel(Node? root, string text)
    {
        if (root == null) return null;
        if (root is Label label && label.Text == text) return label;
        foreach (var child in root.GetChildren())
        {
            var found = FindLabel(child, text);
            if (found != null) return found;
        }
        return null;
    }

    private static List<string> CollectLabels(Node? root)
    {
        var result = new List<string>();
        if (root == null) return result;
        Collect(root, result);
        return result;
    }

    private static void Collect(Node node, List<string> result)
    {
        if (node is Label label && !string.IsNullOrEmpty(label.Text))
            result.Add(label.Text);
        foreach (var child in node.GetChildren())
            Collect(child, result);
    }

    private static void Print(string tag, IEnumerable<string> labels)
    {
        foreach (var text in labels)
            GD.Print($"[OddsSummaryProbe] {tag}={text}");
    }

    private static void SaveScreenshot(SceneTree tree, string name)
    {
        try
        {
            var path = $"C:/Users/13167/Desktop/Mod/STS2Mod-Stats The Spire/8.TEST/1.14.0/{name}";
            var image = tree.Root.GetViewport().GetTexture().GetImage();
            var error = image.SavePng(path);
            GD.Print($"[OddsSummaryProbe] screenshot={name} error={error}");
        }
        catch (Exception ex)
        {
            GD.Print($"[OddsSummaryProbe] screenshot={name} failed={ex.Message}");
        }
    }

    private static async Task Frames(SceneTree tree, int count)
    {
        for (int i = 0; i < count; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
