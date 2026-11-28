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

    private Label _regularLabel = null!;
    private Label _eliteLabel = null!;
    private InfoModPanel? _hoverPanel;
    private float _currentOdds;
    private bool _forced;

    public static PotionOddsIndicator Create()
    {
        var node = new PotionOddsIndicator
        {
            Name = "StatsTheSpirePotionOdds",
            MouseFilter = MouseFilterEnum.Stop,
            CustomMinimumSize = new Vector2(0, 56),
        };
        node.BuildUi();
        return node;
    }

    private void BuildUi()
    {
        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 6);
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

        var summaryBox = new VBoxContainer();
        summaryBox.AddThemeConstantOverride("separation", 0);
        summaryBox.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        summaryBox.MouseFilter = MouseFilterEnum.Ignore;
        hbox.AddChild(summaryBox);

        _regularLabel = CreateSummaryLabel();
        _eliteLabel = CreateSummaryLabel();
        _regularLabel.Text = $"{L.Get("odds.regular_short")} —";
        _eliteLabel.Text = $"{L.Get("odds.elite_short")} —";
        summaryBox.AddChild(_regularLabel);
        summaryBox.AddChild(_eliteLabel);

        MouseEntered += ShowHoverPanel;
        MouseExited += HideHoverPanel;
    }

    private static Label CreateSummaryLabel()
    {
        var label = new Label();
        label.AddThemeFontSizeOverride("font_size", 12);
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
        // Keep the raw value. A negative pity value is meaningful: the game
        // does not clamp it, and an elite bonus can bring it above zero.
        _currentOdds = currentValue;
        _forced = forced;
        float regularOdds = forced ? 1f : Mathf.Clamp(currentValue, 0f, 1f);
        float eliteOdds = forced ? 1f : Mathf.Clamp(currentValue + 0.125f, 0f, 1f);
        _regularLabel.Text = $"{L.Get("odds.regular_short")} {FormatPercent(regularOdds)}";
        _eliteLabel.Text = $"{L.Get("odds.elite_short")} {FormatPercent(eliteOdds)}";
    }

    private static string FormatPercent(float value)
        => (value * 100f).ToString("F1") + "%";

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
