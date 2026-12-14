using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityStats.Collection;
using CommunityStats.Config;
using CommunityStats.UI;
using Godot;
using MegaCrit.Sts2.Core.Modding;

namespace StatsTheSpire.SummonChartProbe;

/// <summary>
/// Test-only probe for the new Summon section. It checks chart labels and
/// row alignment at 480, 660, and 760 pixels.
/// </summary>
[ModInitializer("Initialize")]
public static class SummonChartProbe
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
            if (_ran || _frames < 120) return;
            _ran = true;
            _ = RunAsync(tree);
        };
    }

    private static async Task RunAsync(SceneTree tree)
    {
        int fail = 0;
        PanelContainer? host = null;
        try
        {
            tree.Root.Size = new Vector2I(1920, 1080);
            host = new PanelContainer
            {
                Position = new Vector2(20, 20),
                CustomMinimumSize = new Vector2(0, 1200),
            };
            host.Size = new Vector2(660, 1200);
            tree.Root.AddChild(host);

            var data = new Dictionary<string, ContributionAccum>
            {
                ["OSTY"] = new ContributionAccum
                {
                    SourceId = "OSTY", SourceType = "pet", PetAbsorbed = 5,
                },
                ["BOUND_PHYLACTERY"] = new ContributionAccum
                {
                    SourceId = "BOUND_PHYLACTERY", SourceType = "relic",
                    PetSummoned = 32,
                },
                ["REANIMATE"] = new ContributionAccum
                {
                    SourceId = "REANIMATE", SourceType = "card",
                    PetSummoned = 6, TimesPlayed = 4,
                },
                ["INVOKE"] = new ContributionAccum
                {
                    SourceId = "INVOKE", SourceType = "card",
                    PetSummoned = 2, TimesPlayed = 2,
                },
                ["CARD_AUTO"] = new ContributionAccum
                {
                    SourceId = "CARD_AUTO", SourceType = "card",
                    AutoPlayedCount = 54, DirectDamage = 108,
                    EffectiveBlock = 39, CardsDrawn = 68,
                    EnergyGained = 4, HpHealed = 7,
                },
                ["CARD_CHILD"] = new ContributionAccum
                {
                    SourceId = "CARD_CHILD", SourceType = "card",
                    OriginSourceId = "CARD_AUTO",
                    DirectDamage = 15, EffectiveBlock = 2,
                },
            };

            var chart = ContributionChart.Create(data, "SUMMON_ALIGN_PROBE", isRunLevel: true);
            host.AddChild(chart);
            await Frames(tree, 4);

            var labels = new HashSet<string>();
            CollectLabels(chart, labels);
            if (!labels.Contains(L.Get("chart.summon")))
            {
                GD.Print("[SummonChartProbe] FAIL missing summon header");
                fail++;
            }
            if (!labels.Contains("32  (80.0%)") || !labels.Contains("6  (15.0%)") || !labels.Contains("2  (5.0%)"))
            {
                GD.Print("[SummonChartProbe] FAIL summon values/percentages");
                fail++;
            }

            fail += CheckWidth(tree, chart, 660);
            host.Size = new Vector2(480, 1200);
            await Frames(tree, 4);
            fail += CheckWidth(tree, chart, 480);
            host.Size = new Vector2(760, 1200);
            await Frames(tree, 4);
            fail += CheckWidth(tree, chart, 760);

            GD.Print($"[SummonChartProbe] RESULT {(fail == 0 ? "PASS" : "FAIL")} fail={fail}");
        }
        catch (Exception ex)
        {
            GD.Print($"[SummonChartProbe] FATAL {ex}");
            fail++;
            GD.Print($"[SummonChartProbe] RESULT FAIL fail={fail}");
        }
        finally
        {
            try { host?.QueueFree(); } catch { }
            tree.Quit(fail == 0 ? 0 : 1);
        }
    }

    private static int CheckWidth(SceneTree tree, ContributionChart chart, int width)
    {
        var rows = chart.GetChildren()
            .OfType<PanelContainer>()
            .Select(p => p.GetChildren().OfType<HBoxContainer>().FirstOrDefault())
            .Where(h => h != null && h.GetChildCount() >= 5)
            .ToList();

        float? barX = null, barW = null, barRight = null;
        float? valX = null, valW = null, valRight = null;
        int bad = 0;
        foreach (var row in rows)
        {
            var bar = row!.GetChild(3) as Control;
            var value = row.GetChild(4) as Control;
            if (bar == null || value == null)
            {
                GD.Print($"[SummonChartProbe] width={width} row-missing-control");
                bad++;
                continue;
            }

            float bx = bar.GlobalPosition.X;
            float bw = bar.Size.X;
            float br = bx + bw;
            float vx = value.GlobalPosition.X;
            float vw = value.Size.X;
            float vr = vx + vw;

            barX ??= bx; barW ??= bw; barRight ??= br;
            valX ??= vx; valW ??= vw; valRight ??= vr;
            if (Mathf.Abs(bx - barX.Value) > 1f
                || Mathf.Abs(bw - barW.Value) > 1f
                || Mathf.Abs(br - barRight.Value) > 1f
                || Mathf.Abs(vx - valX.Value) > 1f
                || Mathf.Abs(vw - valW.Value) > 1f
                || Mathf.Abs(vr - valRight.Value) > 1f)
            {
                GD.Print($"[SummonChartProbe] width={width} MISALIGN bar=({bx:F1},{bw:F1},{br:F1}) value=({vx:F1},{vw:F1},{vr:F1})");
                bad++;
            }
        }

        GD.Print(
            $"[SummonChartProbe] width={width} rows={rows.Count} " +
            $"barX={barX:F1} barW={barW:F1} barRight={barRight:F1} " +
            $"valX={valX:F1} valW={valW:F1} valRight={valRight:F1} bad={bad}");
        if (rows.Count < 8)
        {
            GD.Print($"[SummonChartProbe] width={width} row-count={rows.Count} expected>=8");
            bad++;
        }
        return bad;
    }

    private static void CollectLabels(Node node, HashSet<string> labels)
    {
        if (node is Label label) labels.Add(label.Text);
        foreach (Node child in node.GetChildren()) CollectLabels(child, labels);
    }

    private static async Task Frames(SceneTree tree, int count)
    {
        for (int i = 0; i < count; i++)
            await tree.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
    }
}
