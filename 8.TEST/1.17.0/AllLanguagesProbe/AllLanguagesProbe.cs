using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using CommunityStats.Config;
using CommunityStats.UI;
using Godot;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.AllLanguagesProbe;

/// <summary>
/// Test-only probe for the 1.15.0 language tables. It switches the game
/// language through LocManager, checks all keys and placeholders, checks
/// official proper names, renders the real odds panels, and saves screenshots.
/// The probe restores the original language and does not write settings.save.
/// </summary>
[ModInitializer("Initialize")]
public static class AllLanguagesProbe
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
                GD.Print($"[AllLanguagesProbe] FATAL {ex}");
                tree.Quit(1);
            }
        };
    }

    private static async Task RunAsync(SceneTree tree)
    {
        bool pass = true;
        int checks = 0;
        string? original = null;
        try
        {
            if (LocManager.Instance == null)
            {
                GD.Print("[AllLanguagesProbe] LocManager unavailable");
                tree.Quit(1);
                return;
            }
            original = LocManager.Instance.Language;
            var english = L.TextsFor(L.Lang.EN);
            var codes = L.GameLanguageCodes.Concat(new[] { "tur", "tha", "ara" }).ToArray();

            foreach (string code in codes)
            {
                LocManager.Instance.SetLanguage(code);
                await Frames(tree, 2);
                var lang = L.Current;
                bool unsupported = code is "tur" or "tha" or "ara";
                L.Lang expected = code switch
                {
                    "eng" => L.Lang.EN,
                    "zhs" or "zht" => L.Lang.CN,
                    "jpn" => L.Lang.JPN,
                    "kor" => L.Lang.KOR,
                    "deu" => L.Lang.DEU,
                    "fra" => L.Lang.FRA,
                    "ita" => L.Lang.ITA,
                    "spa" => L.Lang.SPA,
                    "esp" => L.Lang.ESP,
                    "ptb" => L.Lang.PTB,
                    "rus" => L.Lang.RUS,
                    "pol" => L.Lang.POL,
                    "ind" => L.Lang.IND,
                    _ => L.Lang.EN,
                };
                bool languageOk = lang == expected;
                pass &= languageOk;
                checks++;

                var table = L.TextsFor(lang);
                int missing = 0;
                int placeholderBad = 0;
                int empty = 0;
                foreach (var (key, source) in english)
                {
                    if (!table.TryGetValue(key, out string? value))
                    {
                        missing++;
                        continue;
                    }
                    if (string.IsNullOrWhiteSpace(value)) empty++;
                    if (!Placeholders(source).SequenceEqual(Placeholders(value))) placeholderBad++;
                }
                bool keysOk = missing == 0 && placeholderBad == 0 && empty == 0;
                pass &= keysOk;
                checks++;

                bool fallbackOk = true;
                if (unsupported)
                {
                    fallbackOk = L.Get("contrib.title") == english["contrib.title"]
                        && L.Get("settings.page_description") == english["settings.page_description"];
                }
                pass &= fallbackOk;
                checks++;

                bool translated = true;
                if (!unsupported && lang is not (L.Lang.EN or L.Lang.CN))
                {
                    translated = L.Get("settings.page_description") != english["settings.page_description"]
                        && L.Get("contrib.title") != english["contrib.title"]
                        && L.Get("potion.pity_note") != english["potion.pity_note"]
                        && L.Get("settings.title").Contains("Stats the Spire", StringComparison.Ordinal)
                        && L.Get("mod.settings_btn").Contains("Stats the Spire", StringComparison.Ordinal);
                }
                pass &= translated;
                checks++;

                bool exactOk = true;
                if (!unsupported && OfficialTerms.Exact.TryGetValue(code, out var exact))
                {
                    foreach (var (key, value) in exact)
                    {
                        if (!string.Equals(L.Get(key), value, StringComparison.Ordinal))
                        {
                            GD.Print($"[AllLanguagesProbe] exact FAIL code={code} key={key} got={L.Get(key)} want={value}");
                            exactOk = false;
                        }
                    }
                }
                pass &= exactOk;
                checks++;

                bool containsOk = true;
                if (!unsupported && OfficialTerms.Contains.TryGetValue(code, out var contains))
                {
                    foreach (var (key, values) in contains)
                    {
                        string actual = L.Get(key);
                        foreach (string value in values)
                        {
                            if (!actual.Contains(value, StringComparison.Ordinal))
                            {
                                GD.Print($"[AllLanguagesProbe] contains FAIL code={code} key={key} missing={value}");
                                containsOk = false;
                            }
                        }
                    }
                }
                pass &= containsOk;
                checks++;

                bool uiOk = true;
                if (!unsupported && lang is not (L.Lang.EN or L.Lang.CN))
                {
                    uiOk = await CheckUi(tree, code, lang);
                }
                pass &= uiOk;
                checks++;

                GD.Print($"[AllLanguagesProbe] code={code} lang={lang} language={languageOk} keys={keysOk}({table.Count}) fallback={fallbackOk} translated={translated} exact={exactOk} contains={containsOk} ui={uiOk}");
            }

            GD.Print($"[AllLanguagesProbe] checks={checks} RESULT {(pass ? "PASS" : "FAIL")}");
        }
        catch (Exception ex)
        {
            GD.Print($"[AllLanguagesProbe] FAIL {ex}");
            pass = false;
        }
        finally
        {
            try
            {
                if (original != null && LocManager.Instance != null)
                    LocManager.Instance.SetLanguage(original);
            }
            catch (Exception ex)
            {
                GD.Print($"[AllLanguagesProbe] restore failed: {ex.Message}");
            }
            tree.Quit(pass ? 0 : 1);
        }
    }

    private static async Task<bool> CheckUi(SceneTree tree, string code, L.Lang lang)
    {
        CardDropOddsIndicator? card = null;
        PotionOddsIndicator? potion = null;
        bool ok = true;
        try
        {
            card = CardDropOddsIndicator.Create();
            card.Position = new Vector2(100, 100);
            tree.Root.AddChild(card);
            card.UpdateOffset(-0.045f);
            potion = PotionOddsIndicator.Create();
            potion.Position = new Vector2(600, 100);
            tree.Root.AddChild(potion);
            potion.UpdateOdds(-0.10f);
            await Frames(tree, 2);

            var showCard = typeof(CardDropOddsIndicator).GetMethod("ShowHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var cardPanelField = typeof(CardDropOddsIndicator).GetField("_hoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var showPotion = typeof(PotionOddsIndicator).GetMethod("ShowHoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            var potionPanelField = typeof(PotionOddsIndicator).GetField("_hoverPanel", BindingFlags.Instance | BindingFlags.NonPublic);
            if (showCard == null || cardPanelField == null || showPotion == null || potionPanelField == null)
            {
                GD.Print($"[AllLanguagesProbe] ui access FAIL code={code}");
                return false;
            }

            showCard.Invoke(card, null);
            await Frames(tree, 2);
            var cardPanel = cardPanelField.GetValue(card) as InfoModPanel;
            var cardLabels = CollectLabels(cardPanel);
            bool cardOk = cardPanel != null
                && cardLabels.Contains(L.Get("carddrop.title"))
                && cardLabels.Contains(L.Get("carddrop.extra_groups_note"))
                && cardPanel.Size.X <= 1200f
                && cardPanel.Size.Y <= 900f;
            if (!cardOk)
                GD.Print($"[AllLanguagesProbe] ui card FAIL code={code} size={cardPanel?.Size} labels={cardLabels.Count}");

            showPotion.Invoke(potion, null);
            await Frames(tree, 2);
            var potionPanel = potionPanelField.GetValue(potion) as InfoModPanel;
            var potionLabels = CollectLabels(potionPanel);
            bool potionOk = potionPanel != null
                && potionLabels.Contains(L.Get("potion.title"))
                && potionLabels.Contains(L.Get("potion.pity_note"))
                && potionPanel.Size.X <= 1200f
                && potionPanel.Size.Y <= 900f;
            if (!potionOk)
                GD.Print($"[AllLanguagesProbe] ui potion FAIL code={code} size={potionPanel?.Size} labels={potionLabels.Count}");

            ok = cardOk && potionOk;
            if (ok)
            {
                await Frames(tree, 2);
                SaveScreenshot(tree, $"all-lang-{code}.png");
            }
            return ok;
        }
        finally
        {
            try { card?.QueueFree(); } catch { }
            try { potion?.QueueFree(); } catch { }
        }
    }

    private static string[] Placeholders(string text) =>
        Regex.Matches(text, @"\{\d+\}").Select(m => m.Value).OrderBy(v => v, StringComparer.Ordinal).ToArray();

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

    private static void SaveScreenshot(SceneTree tree, string name)
    {
        try
        {
            var path = $"C:/Users/13167/Desktop/Mod/STS2Mod-Stats The Spire/8.TEST/1.15.0/{name}";
            var image = tree.Root.GetViewport().GetTexture().GetImage();
            var error = image.SavePng(path);
            GD.Print($"[AllLanguagesProbe] screenshot={name} error={error}");
        }
        catch (Exception ex)
        {
            GD.Print($"[AllLanguagesProbe] screenshot={name} failed={ex.Message}");
        }
    }

    private static async Task Frames(SceneTree tree, int count)
    {
        for (int i = 0; i < count; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
