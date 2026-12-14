using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using CommunityStats.Config;
using CommunityStats.UI;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.HelpProbe;

/// <summary>
/// Test-only probe. Builds the real contribution help panel, then checks that
/// every bar colour in ContributionChart.HelpLegend has one legend row and
/// that the upgrade/sub-bar metric definitions are present.
/// </summary>
[ModInitializer("Initialize")]
public static class HelpProbe
{
    private static int _frames;
    private static bool _ran;

    public static void Initialize()
    {
        if (Engine.GetMainLoop() is not SceneTree tree) return;
        tree.ProcessFrame += () =>
        {
            _frames++;
            if (_ran || _frames < 240) return;
            _ran = true;
            try
            {
                Run(tree);
            }
            catch (Exception ex)
            {
                GD.Print($"[HelpProbe] FATAL {ex}");
                tree.Quit(1);
            }
        };
    }

    private static void Run(SceneTree tree)
    {
        var chartType = typeof(ContributionPanel).Assembly.GetType("CommunityStats.UI.ContributionChart");
        var field = chartType?.GetField("HelpLegend", BindingFlags.Static | BindingFlags.NonPublic);
        if (field?.GetValue(null) is not IEnumerable entries)
        {
            GD.Print("[HelpProbe] FAIL HelpLegend not found");
            tree.Quit(1);
            return;
        }

        var expected = new List<(Color Color, string Text)>();
        foreach (var entry in entries)
        {
            var entryType = entry!.GetType();
            var color = (Color)entryType.GetField("Item1")!.GetValue(entry)!;
            var key = (string)entryType.GetField("Item2")!.GetValue(entry)!;
            expected.Add((color, L.Get(key)));
        }

        var build = typeof(ContributionPanel).GetMethod("BuildHelpPanel", BindingFlags.Instance | BindingFlags.NonPublic);
        if (build?.Invoke(ContributionPanel.Instance, null) is not PanelContainer help)
        {
            GD.Print("[HelpProbe] FAIL BuildHelpPanel");
            tree.Quit(1);
            return;
        }

        var rows = new List<(Color Color, string Text)>();
        foreach (var node in Walk(help))
        {
            if (node is HBoxContainer row && row.GetChildCount() == 2
                && row.GetChild(0) is Panel swatch && row.GetChild(1) is Label label)
            {
                var style = swatch.GetThemeStylebox("panel") as StyleBoxFlat;
                if (style != null)
                    rows.Add((style.BgColor, label.Text));
            }
        }

        var labels = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in Walk(help))
            if (node is Label label)
                labels.Add(label.Text);

        bool pass = rows.Count == expected.Count && expected.Count == 15;
        for (int i = 0; i < Math.Min(rows.Count, expected.Count); i++)
        {
            if (rows[i].Text != expected[i].Text || rows[i].Color != expected[i].Color)
            {
                GD.Print($"[HelpProbe] row[{i}] expected='{expected[i].Text}' actual='{rows[i].Text}'");
                pass = false;
            }
        }

        foreach (string key in new[] { "contrib.help_upgrade", "contrib.help_sub", "contrib.help_max_hp", "contrib.help_summon" })
        {
            string text = L.Get(key);
            if (text == key || string.IsNullOrWhiteSpace(text) || !labels.Contains(text))
            {
                GD.Print($"[HelpProbe] metric missing key={key} text='{text}'");
                pass = false;
            }
        }

        if (!pass)
        {
            GD.Print($"[HelpProbe] RESULT FAIL rows={rows.Count} expected={expected.Count}");
            tree.Quit(1);
            return;
        }

        GD.Print($"[HelpProbe] RESULT PASS rows={rows.Count} metrics=4");
        tree.Quit(0);
    }

    private static IEnumerable<Node> Walk(Node root)
    {
        yield return root;
        foreach (var child in root.GetChildren())
        {
            if (child is Node node)
                foreach (var nested in Walk(node))
                    yield return nested;
        }
    }
}
