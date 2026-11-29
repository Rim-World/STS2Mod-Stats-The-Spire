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
/// Test-only probe for the 1.14.4 bilingual odds text. It creates the real
/// indicators, checks the numeric labels, rare-card icon, fixed width, topbar
/// spacing, and the compact card-table layout.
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
            var cardSummaryLabel = cardSummary.Count == 1 ? FindLabel(card, cardSummary[0]) : null;
            int cardFontSize = cardSummaryLabel?.GetThemeFontSize("font_size") ?? -1;
            float cardTextWidth = MeasureText(cardSummaryLabel, cardFontSize);
            bool cardSummaryOk =
                cardSummary.Count == 1
                && cardSummary[0] == "0.5% / 18.3%"
                && !cardSummary[0].Contains("普通", StringComparison.Ordinal)
                && !cardSummary[0].Contains("精英", StringComparison.Ordinal)
                && card.Size.X >= 198f
                && cardFontSize >= 18
                && cardTextWidth <= 142f;
            GD.Print($"[OddsSummaryProbe] cardSummary={cardSummaryOk} size={card.Size} font={cardFontSize} textW={cardTextWidth:F1}");
            var summaryFont = cardSummaryLabel?.GetThemeFont("font");
            if (summaryFont != null)
            {
                foreach (var sample in new[] { "0% / 2.5%", "0.5% / 18.3%", "18.3% / 18.3%", "100% / 100%" })
                    GD.Print($"[OddsSummaryProbe] width {sample} = {summaryFont.GetStringSize(sample, HorizontalAlignment.Left, -1, 20).X:F1}");
            }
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
                const string expectedCardNote = "转经轮、白星、狩猎的奖励组未记入本组；\n它们可能改变后续偏移。";
                bool cardNoteOk = panelLabels.Contains(expectedCardNote)
                    && !panelLabels.Any(text => text.Contains("不计入本组", StringComparison.Ordinal));
                bool tableOk = panel != null
                    && panelLabels.Contains(L.Get("carddrop.title"))
                    && panelLabels.Contains(L.Get("carddrop.at_least_one"))
                    && panelLabels.Contains(L.Get("carddrop.extra_groups_note"))
                    && cardNoteOk;
                var content = panel?.GetNodeOrNull<VBoxContainer>("Content");
                int separation = content?.GetThemeConstant("separation") ?? -1;
                var note = FindLabel(panel, L.Get("carddrop.extra_groups_note"));
                bool noteWraps = note?.AutowrapMode != TextServer.AutowrapMode.Off;
                GD.Print($"[OddsSummaryProbe] cardPanel={tableOk} noteText={cardNoteOk} separation={separation} noteWraps={noteWraps} size={panel?.Size}");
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
            var potionSummaryLabel = potionLabels.Count == 1 ? FindLabel(potion, potionLabels[0]) : null;
            int potionFontSize = potionSummaryLabel?.GetThemeFontSize("font_size") ?? -1;
            float potionTextWidth = MeasureText(potionSummaryLabel, potionFontSize);
            bool potionOk =
                potionLabels.Count == 1
                && potionLabels[0] == "0% / 2.5%"
                && !potionLabels[0].Contains("普通", StringComparison.Ordinal)
                && !potionLabels[0].Contains("精英", StringComparison.Ordinal)
                && potion.Size.X >= 198f
                && potionFontSize >= 18
                && potionTextWidth <= 142f;
            GD.Print($"[OddsSummaryProbe] potionSummary={potionOk} size={potion.Size} font={potionFontSize} textW={potionTextWidth:F1}");
            pass &= potionOk;

            potion.UpdateOdds(-0.10f, forced: true);
            await Frames(tree, 1);
            var forcedLabels = CollectLabels(potion);
            bool forcedOk = forcedLabels.Count == 1 && forcedLabels[0] == "100% / 100%";
            GD.Print($"[OddsSummaryProbe] potionForced={forcedOk}");
            pass &= forcedOk;

            potion.UpdateOdds(-0.10f);
            await Frames(tree, 1);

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
                const string expectedPotionTitle = "下一场战斗药水掉落概率";
                const string expectedPotionNote = "基础概率 40%。掉落药水后，下次 -10 个百分点；未掉落则 +10 个百分点。\n精英战额外 +12.5 个百分点。进阶难度不改变药水概率；没有重置机制。";
                bool potionTextOk = labels.Contains(expectedPotionTitle)
                    && labels.Contains(expectedPotionNote)
                    && !labels.Any(text => text.Contains("掉出", StringComparison.Ordinal));
                bool detailsOk = panel != null
                    && labels.Contains(L.Get("potion.regular"))
                    && labels.Contains(L.Get("potion.elite"))
                    && labels.Contains(L.Get("potion.pity_note"))
                    && potionTextOk;
                GD.Print($"[OddsSummaryProbe] potionPanel={detailsOk} text={potionTextOk}");
                pass &= detailsOk;
                await Frames(tree, 2);
                SaveScreenshot(tree, "odds-potion-panel.png");
            }

            var en = typeof(L).GetField("EN", BindingFlags.Static | BindingFlags.NonPublic)
                ?.GetValue(null) as Dictionary<string, string>;
            string? enTitle = null;
            string? enPity = null;
            string? enCard = null;
            bool enTextOk = en != null
                && en.TryGetValue("potion.title", out enTitle)
                && en.TryGetValue("potion.pity_note", out enPity)
                && en.TryGetValue("carddrop.extra_groups_note", out enCard)
                && enTitle == "Potion Drop Chance (Next Combat)"
                && enPity == "Base 40%. After a potion drops, the next chance decreases by 10 percentage points. If no potion drops, the next chance increases by 10 percentage points.\nElite rooms add 12.5 percentage points. Ascension does not change potion odds. There is no reset."
                && enCard == "Extra groups from Prayer Wheel, White Star, and The Hunt are not counted in this group;\nthey can change later odds."
                && !enPity.Contains("10 points", StringComparison.Ordinal)
                && !enPity.Contains("a potion roll", StringComparison.Ordinal)
                && !enPity.Contains("a miss", StringComparison.Ordinal)
                && !enCard.Contains("are excluded", StringComparison.Ordinal);
            GD.Print($"[OddsSummaryProbe] enText={enTextOk} title={enTitle}");
            pass &= enTextOk;

            var hidePotion = typeof(PotionOddsIndicator).GetMethod(
                "HideHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            hidePotion?.Invoke(potion, null);

            card.GetParent()?.RemoveChild(card);
            potion.GetParent()?.RemoveChild(potion);
            var layout = new HBoxContainer
            {
                Position = new Vector2(100, 150),
                CustomMinimumSize = new Vector2(700, 56),
            };
            layout.AddThemeConstantOverride("separation", 6);
            layout.AddChild(new Control { CustomMinimumSize = new Vector2(24, 0) });
            layout.AddChild(card);
            layout.AddChild(potion);
            tree.Root.AddChild(layout);
            card.Visible = true;
            potion.Visible = true;
            await Frames(tree, 2);
            bool layoutOk = card.Size.X >= 198f
                && card.Position.X >= 24f
                && potion.Position.X >= card.Position.X + card.Size.X + 6f
                && potion.Size.X >= 198f;
            GD.Print($"[OddsSummaryProbe] topbarLayout={layoutOk} cardX={card.Position.X} cardW={card.Size.X} potionX={potion.Position.X} potionW={potion.Size.X}");
            pass &= layoutOk;
            SaveScreenshot(tree, "odds-topbar-layout.png");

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

    private static float MeasureText(Label? label, int fontSize)
    {
        if (label == null || fontSize <= 0) return float.MaxValue;
        try
        {
            return label.GetThemeFont("font").GetStringSize(
                label.Text, HorizontalAlignment.Left, -1, fontSize).X;
        }
        catch
        {
            return float.MaxValue;
        }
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
            var path = $"C:/Users/13167/Desktop/Mod/STS2Mod-Stats The Spire/8.TEST/1.14.4/{name}";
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
