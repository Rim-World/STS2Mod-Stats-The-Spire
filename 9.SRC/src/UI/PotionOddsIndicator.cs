using System;
using System.Linq;
using CommunityStats.Config;
using CommunityStats.Util;
using Godot;

namespace CommunityStats.UI;

/// <summary>
/// Compact corner indicator showing current potion drop odds.
/// Hovering expands an InfoModPanel with cumulative N-combat odds. PRD 3.9.
/// </summary>
public partial class PotionOddsIndicator : Control
{
    private static readonly Color GoldColor = new("#EFC851");
    private static readonly Color CreamColor = new("#FFF6E2");
    private const float IconSize = 52f;
    private const float SummaryTextWidth = 144f;
    private const float RowWidth = IconSize + 6f + SummaryTextWidth;
    private const int SummaryFontSize = 20;
    private static readonly Color HeaderColor = new(0.62f, 0.62f, 0.72f);

    private Label _summaryLabel = null!;
    private InfoModPanel? _hoverPanel;
    private float _currentOdds;
    private bool _forced;

    public static PotionOddsIndicator Create()
    {
        var node = new PotionOddsIndicator
        {
            Name = "StatsTheSpirePotionOdds",
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(RowWidth, 56),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        node.BuildUi();
        return node;
    }

    private void BuildUi()
    {
        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 6);
        hbox.CustomMinimumSize = new Vector2(RowWidth, 56);
        hbox.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
        hbox.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        hbox.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(hbox);

        Control iconNode;
        var icon = LoadNativeTexture(
            "atlases/potion_atlas.sprites/attack_potion.tres",
            "atlases/potion_atlas.sprites/attack_potion.png");
        if (icon != null)
        {
            iconNode = new TextureRect
            {
                Texture = icon,
                CustomMinimumSize = new Vector2(IconSize, IconSize),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                SizeFlagsHorizontal = SizeFlags.ShrinkCenter,
                MouseFilter = MouseFilterEnum.Ignore,
            };
        }
        else
        {
            var lbl = new Label { Text = "🧪" };
            lbl.AddThemeFontSizeOverride("font_size", 24);
            lbl.AddThemeColorOverride("font_color", GoldColor);
            lbl.HorizontalAlignment = HorizontalAlignment.Center;
            lbl.CustomMinimumSize = new Vector2(IconSize, IconSize);
            iconNode = lbl;
        }
        hbox.AddChild(iconNode);

        _summaryLabel = CreateSummaryLabel();
        _summaryLabel.Text = "— / —";
        hbox.AddChild(_summaryLabel);

        MouseEntered += ShowHoverPanel;
        MouseExited += HideHoverPanel;
    }

    private static Label CreateSummaryLabel()
    {
        var label = new Label
        {
            CustomMinimumSize = new Vector2(SummaryTextWidth, 0),
        };
        label.AddThemeFontSizeOverride("font_size", SummaryFontSize);
        label.AddThemeColorOverride("font_color", CreamColor);
        label.VerticalAlignment = VerticalAlignment.Center;
        label.HorizontalAlignment = HorizontalAlignment.Left;
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    private static Texture2D? LoadNativeTexture(params string[] candidates)
    {
        foreach (var path in candidates)
        {
            try
            {
                var resolved = MegaCrit.Sts2.Core.Helpers.ImageHelper.GetImagePath(path);
                if (Godot.ResourceLoader.Exists(resolved))
                    return Godot.ResourceLoader.Load<Texture2D>(resolved, null, ResourceLoader.CacheMode.Reuse);
            }
            catch { }
        }
        // Final fallback: try resources cached by PreloadManager.
        try
        {
            // Round 9: AttackPotion (was DISTILLED_CHAOS).
            var attack = MegaCrit.Sts2.Core.Models.ModelDb.AllPotions
                .FirstOrDefault(p => p.Id.Entry == "ATTACK_POTION");
            return attack?.Image;
        }
        catch { return null; }
    }

    public void UpdateOdds(float currentValue, bool forced = false)
    {
        // PotionRewardOdds starts at 0.4. Roll subtracts 0.1 on a potion
        // and adds 0.1 on a miss; it never resets to 0.4. Elite rooms add
        // eliteBonus * 0.5 = 0.125. Ascension has no potion-odds branch.
        // Keep the raw value. A negative pity value is meaningful: the game
        // does not clamp it, and an elite bonus can bring it above zero.
        _currentOdds = currentValue;
        _forced = forced;
        float regularOdds = forced ? 1f : Mathf.Clamp(currentValue, 0f, 1f);
        float eliteOdds = forced ? 1f : Mathf.Clamp(currentValue + 0.125f, 0f, 1f);
        _summaryLabel.Text =
            $"{FormatCompactPercent(regularOdds)} / {FormatCompactPercent(eliteOdds)}";
    }

    private static string FormatPercent(float value)
        => (value * 100f).ToString("F1") + "%";

    private static string FormatCompactPercent(float value)
    {
        string text = (value * 100f).ToString("F1");
        if (text.EndsWith(".0", StringComparison.Ordinal))
            text = text[..^2];
        return text + "%";
    }

    private void ShowHoverPanel()
    {
        if (_hoverPanel != null) return;
        if (RunContextInfo.IsBlitz()) return;

        _hoverPanel = InfoModPanel.Create(L.Get("potion.title"), L.Get("potion.subtitle"));
        _hoverPanel.AddSeparator();

        // PotionRewardOdds.Roll computes current + eliteBonus * 0.5.
        // The addition uses the raw value, so -10% + 12.5% = 2.5%.
        float regularOdds = _forced ? 1f : Mathf.Clamp(_currentOdds, 0f, 1f);
        float eliteOdds = _forced ? 1f : Mathf.Clamp(_currentOdds + 0.125f, 0f, 1f);
        _hoverPanel.AddRow(L.Get("potion.regular"), FormatPercent(regularOdds));
        _hoverPanel.AddRow(L.Get("potion.elite"), FormatPercent(eliteOdds));
        _hoverPanel.AddWrappedLabel(L.Get("potion.pity_note"), HeaderColor, 11, 240f);

        AddChild(_hoverPanel);
        _hoverPanel.ZIndex = 500;
        _hoverPanel.GlobalPosition = GlobalPosition + new Vector2(0, Size.Y + 4f);
    }

    private void HideHoverPanel()
    {
        if (_hoverPanel == null) return;
        _hoverPanel.QueueFree();
        _hoverPanel = null;
    }
}
