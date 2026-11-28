using System;
using System.Collections.Generic;
using System.Linq;
using CommunityStats.Config;
using CommunityStats.Util;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace CommunityStats.UI;

/// <summary>
/// Compact corner indicator for the next base card reward. Hovering expands
/// an InfoModPanel with the exact rare-count distribution for the next
/// regular or elite reward group. PRD RQ-031.
/// </summary>
public partial class CardDropOddsIndicator : Control
{
    private static readonly Color GoldColor = new("#EFC851");
    private static readonly Color CreamColor = new("#FFF6E2");

    private static readonly Color HeaderColor = new(0.62f, 0.62f, 0.72f);
    private const float NameColumnWidth = 92f;
    private const float ValueColumnWidth = 68f;
    private const float IconSize = 52f;
    private const int CompactContentSeparation = 1;

    // These two values are private inside CardRarityOdds. Keep the copies
    // together here; the pure calculator receives them as arguments.
    private const double RareOffsetReset = -0.05;
    private const double MaxRareOffset = 0.4;

    private InfoModPanel? _hoverPanel;
    private Label _regularSummary = null!;
    private Label _eliteSummary = null!;
    private float _currentOffset = -0.05f;

    // STS2 base rates come from CardRarityOdds, because the Scarcity
    // ascension (A7+) changes both regular and elite values.

    public static CardDropOddsIndicator Create()
    {
        var node = new CardDropOddsIndicator
        {
            Name = "StatsTheSpireCardDropOdds",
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

        // Native reward-screen rare (gold) card icon.
        Control iconNode;
        var icon = LoadNativeTexture(
            "ui/reward_screen/reward_icon_rare.png",
            "ui/reward_screen/reward_icon_rare.tres");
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
            var lbl = new Label { Text = "🃏" };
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

        _regularSummary = CreateSummaryLabel();
        _eliteSummary = CreateSummaryLabel();
        _regularSummary.Text = $"{L.Get("odds.regular_short")} —";
        _eliteSummary.Text = $"{L.Get("odds.elite_short")} —";
        summaryBox.AddChild(_regularSummary);
        summaryBox.AddChild(_eliteSummary);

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
        return null;
    }

    /// <summary>
    /// Update using the current pity offset (CardRarityOdds.CurrentValue).
    /// </summary>
    public void UpdateOffset(float offset)
    {
        _currentOffset = offset;
        RefreshSummary();
    }

    private void RefreshSummary()
    {
        try
        {
            var state = RunContextInfo.CurrentState;
            var roomType = ResolveRoomType(state);
            if (roomType == RoomType.Boss)
            {
                _regularSummary.Text = $"{L.Get("carddrop.boss_short")} 100.0%";
                _eliteSummary.Visible = false;
                return;
            }

            _eliteSummary.Visible = true;
            var odds = BuildOdds();
            if (odds.Regular == null || odds.Elite == null)
            {
                SetSummaryPending();
                return;
            }

            _regularSummary.Text =
                $"{L.Get("odds.regular_short")} {FormatPercent(odds.Regular.AtLeastOneRare)}";
            _eliteSummary.Text =
                $"{L.Get("odds.elite_short")} {FormatPercent(odds.Elite.AtLeastOneRare)}";
        }
        catch
        {
            SetSummaryPending();
        }
    }

    private void SetSummaryPending()
    {
        _regularSummary.Text = $"{L.Get("odds.regular_short")} —";
        _eliteSummary.Text = $"{L.Get("odds.elite_short")} —";
        _eliteSummary.Visible = true;
    }

    private void ShowHoverPanel()
    {
        if (_hoverPanel != null) return;
        if (RunContextInfo.IsBlitz()) return;

        try
        {
            BuildHoverPanel();
        }
        catch (Exception ex)
        {
            try
            {
                GD.PrintErr($"[StatsTheSpire][CardDrop] probability unavailable: {ex.GetType().Name}: {ex.Message}");
            }
            catch { }

            try
            {
                _hoverPanel?.QueueFree();
            }
            catch { }
            _hoverPanel = null;

            try
            {
                _hoverPanel = InfoModPanel.Create(L.Get("carddrop.title"), L.Get("carddrop.unavailable"));
                _hoverPanel.AddSeparator();
                _hoverPanel.AddLabel(L.Get("carddrop.unavailable"), HeaderColor, 11);
                AttachHoverPanel();
            }
            catch
            {
                _hoverPanel = null;
            }
        }
    }

    private readonly record struct CardDropSnapshot(
        RoomType? RoomType,
        int GroupSize,
        CardRewardGroupOddsResult? Regular,
        CardRewardGroupOddsResult? Elite);

    private void BuildHoverPanel()
    {
        var odds = BuildOdds();
        _hoverPanel = InfoModPanel.Create(
            L.Get("carddrop.title"),
            L.Get(odds.GroupSize == 4 ? "carddrop.subtitle_4" : "carddrop.subtitle_3"),
            CompactContentSeparation);
        _hoverPanel.AddSeparator();

        // Boss rewards use the fixed boss table. The fourth card from
        // LastingCandy also uses the boss table, so every card stays rare.
        if (odds.RoomType == RoomType.Boss)
        {
            _hoverPanel.AddRow(
                string.Format(L.Get("carddrop.boss_group"), odds.GroupSize),
                "100.0%", GoldColor, GoldColor);
            AddExtraGroupsNote();
            AttachHoverPanel();
            return;
        }

        if (odds.Regular == null || odds.Elite == null)
            throw new InvalidOperationException("Card reward odds unavailable.");

        var regular = odds.Regular;
        var elite = odds.Elite;

        AddHeaderRow();
        for (int rareCount = 0; rareCount <= odds.GroupSize; rareCount++)
        {
            var color = rareCount == 0 ? CreamColor : GoldColor;
            AddTableRow(
                string.Format(L.Get("carddrop.rare_count"), rareCount),
                regular.RareCountProbabilities[rareCount],
                elite.RareCountProbabilities[rareCount],
                color);
        }
        AddTableRow(
            L.Get("carddrop.at_least_one"),
            regular.AtLeastOneRare,
            elite.AtLeastOneRare,
            GoldColor);

        AddExtraGroupsNote();
        AttachHoverPanel();
    }

    private CardDropSnapshot BuildOdds()
    {
        var state = RunContextInfo.CurrentState;
        var player = RunContextInfo.GetLocalPlayer(state);
        var roomType = ResolveRoomType(state);
        bool hasBigGameHunter = RunContextInfo.HasBigGameHunter(state);
        bool bigGameHunterElite = roomType == RoomType.Elite && hasBigGameHunter;
        int groupSize = ResolveGroupSize(player, requireRarePower: bigGameHunterElite);

        if (roomType == RoomType.Boss)
            return new CardDropSnapshot(roomType, groupSize, null, null);

        double regularRareBase = CardRarityOdds.RegularRareOdds;
        double regularUncommonBase = CardRarityOdds.regularUncommonOdds;
        double eliteRareBase = CardRarityOdds.EliteRareOdds;
        double eliteUncommonBase = CardRarityOdds.eliteUncommonOdds;
        double growth = ResolveGrowth(player);
        var allowed = ResolveAllowedRarities(player);

        var regularProfiles = BuildOffsetProfiles(
            regularRareBase, regularUncommonBase, growth, groupSize);
        var regular = CardRewardGroupOdds.Calculate(
            regularProfiles, _currentOffset, allowed, RareOffsetReset, MaxRareOffset);

        CardRewardGroupOddsResult elite;
        if (hasBigGameHunter)
        {
            // BigGameHunter mutates the shared CardCreationOptions to
            // Uniform + rare filter. That mutation is still present when
            // LastingCandy creates its fourth card, so all four are rare.
            var eliteProfiles = BuildBigGameHunterProfiles(groupSize);
            elite = CardRewardGroupOdds.Calculate(
                eliteProfiles, _currentOffset, allowed, RareOffsetReset, MaxRareOffset);
        }
        else
        {
            var eliteProfiles = BuildOffsetProfiles(
                eliteRareBase, eliteUncommonBase, growth, groupSize);
            elite = CardRewardGroupOdds.Calculate(
                eliteProfiles, _currentOffset, allowed, RareOffsetReset, MaxRareOffset);
        }

        return new CardDropSnapshot(roomType, groupSize, regular, elite);
    }

    private static List<CardRewardRollProfile> BuildOffsetProfiles(
        double baseRare, double baseUncommon, double growth, int groupSize)
    {
        var profiles = new List<CardRewardRollProfile>(groupSize);
        for (int i = 0; i < 3; i++)
            profiles.Add(CardRewardRollProfile.OffsetRoll(baseRare, baseUncommon, growth));
        if (groupSize == 4)
            profiles.Add(CardRewardRollProfile.BaseRoll(baseRare, baseUncommon));
        return profiles;
    }

    private static List<CardRewardRollProfile> BuildBigGameHunterProfiles(int groupSize)
    {
        var profiles = new List<CardRewardRollProfile>(groupSize);
        for (int i = 0; i < groupSize; i++)
            profiles.Add(CardRewardRollProfile.FixedRare());
        return profiles;
    }

    private int ResolveGroupSize(Player? player, bool requireRarePower)
    {
        if (player == null) return 3;

        try
        {
            var candy = player.GetRelic<LastingCandy>();
            if (candy == null) return 3;
            bool hasPower = HasPowerCard(player, requireRarePower);
            return CardRewardGroupOdds.WillLastingCandyAddFourthCard(
                candy.CombatRewardsSeen, hasLastingCandy: true, hasPowerCard: hasPower)
                ? 4
                : 3;
        }
        catch
        {
            return 3;
        }
    }

    private static bool HasPowerCard(Player player, bool requireRare)
    {
        try
        {
            var options = CardCreationOptions.ForRoom(player, RoomType.Monster);
            return options.GetPossibleCards(player)
                .Any(c => c.Type == CardType.Power && (!requireRare || c.Rarity == CardRarity.Rare));
        }
        catch
        {
            return false;
        }
    }

    private static double ResolveGrowth(Player? player)
    {
        try
        {
            if (player?.PlayerOdds?.CardRarity != null)
                return player.PlayerOdds.CardRarity.RarityGrowth;
        }
        catch { }
        return 0.01;
    }

    private static CardRewardRarityMask ResolveAllowedRarities(Player? player)
    {
        if (player == null) return CardRewardRarityMask.All;

        try
        {
            var options = CardCreationOptions.ForRoom(player, RoomType.Monster);
            CardRewardRarityMask mask = CardRewardRarityMask.None;
            foreach (var card in options.GetPossibleCards(player))
            {
                switch (card.Rarity)
                {
                    case CardRarity.Common:
                        mask |= CardRewardRarityMask.Common;
                        break;
                    case CardRarity.Uncommon:
                        mask |= CardRewardRarityMask.Uncommon;
                        break;
                    case CardRarity.Rare:
                        mask |= CardRewardRarityMask.Rare;
                        break;
                }
            }
            return mask == CardRewardRarityMask.None ? CardRewardRarityMask.All : mask;
        }
        catch
        {
            return CardRewardRarityMask.All;
        }
    }

    private static RoomType? ResolveRoomType(IRunState? state)
    {
        try
        {
            return state?.CurrentRoom?.RoomType;
        }
        catch
        {
            return null;
        }
    }

    private void AddExtraGroupsNote()
    {
        _hoverPanel!.AddWrappedLabel(L.Get("carddrop.extra_groups_note"), HeaderColor, 11, 240f);
    }

    private void AttachHoverPanel()
    {
        AddChild(_hoverPanel!);
        _hoverPanel!.ZIndex = 500;
        _hoverPanel.GlobalPosition = GlobalPosition + new Vector2(0, Size.Y + 4f);
    }

    private void AddHeaderRow()
    {
        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);

        var spacer = new Label { Text = "" };
        spacer.AddThemeFontSizeOverride("font_size", 12);
        spacer.CustomMinimumSize = new Vector2(NameColumnWidth, 0);
        spacer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hbox.AddChild(spacer);

        var reg = new Label { Text = L.Get("carddrop.col_regular") };
        reg.AddThemeFontSizeOverride("font_size", 12);
        reg.AddThemeColorOverride("font_color", HeaderColor);
        reg.CustomMinimumSize = new Vector2(ValueColumnWidth, 0);
        reg.HorizontalAlignment = HorizontalAlignment.Right;
        hbox.AddChild(reg);

        var eli = new Label { Text = L.Get("carddrop.col_elite") };
        eli.AddThemeFontSizeOverride("font_size", 12);
        eli.AddThemeColorOverride("font_color", HeaderColor);
        eli.CustomMinimumSize = new Vector2(ValueColumnWidth, 0);
        eli.HorizontalAlignment = HorizontalAlignment.Right;
        hbox.AddChild(eli);

        _hoverPanel!.AddCustom(hbox);
    }

    private void AddTableRow(string label, double regular, double elite, Color color)
    {
        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);

        var name = new Label { Text = label };
        name.AddThemeFontSizeOverride("font_size", 12);
        name.AddThemeColorOverride("font_color", color);
        name.CustomMinimumSize = new Vector2(NameColumnWidth, 0);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hbox.AddChild(name);

        var reg = new Label { Text = FormatPercent(regular) };
        reg.AddThemeFontSizeOverride("font_size", 12);
        reg.AddThemeColorOverride("font_color", color);
        reg.CustomMinimumSize = new Vector2(ValueColumnWidth, 0);
        reg.HorizontalAlignment = HorizontalAlignment.Right;
        hbox.AddChild(reg);

        var eli = new Label { Text = FormatPercent(elite) };
        eli.AddThemeFontSizeOverride("font_size", 12);
        eli.AddThemeColorOverride("font_color", color);
        eli.CustomMinimumSize = new Vector2(ValueColumnWidth, 0);
        eli.HorizontalAlignment = HorizontalAlignment.Right;
        hbox.AddChild(eli);

        _hoverPanel!.AddCustom(hbox);
    }

    private static string FormatPercent(double value)
        => (value * 100.0).ToString("F1") + "%";

    private void HideHoverPanel()
    {
        if (_hoverPanel == null) return;
        _hoverPanel.QueueFree();
        _hoverPanel = null;
    }
}
