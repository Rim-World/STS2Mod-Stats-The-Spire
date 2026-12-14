using System;
using Godot;
using MegaCrit.Sts2.Core.Localization;

namespace CommunityStats.Config;

/// <summary>
/// Compile-time UI localisation for the mod. The active language follows the
/// game's language. Unsupported game languages fall back to English.
/// </summary>
public static partial class L
{
    public enum Lang { EN, CN, JPN, KOR, DEU, FRA, ITA, SPA, ESP, PTB, RUS, POL, IND }

    public static readonly IReadOnlyList<Lang> AllLanguages = new[]
    {
        Lang.EN, Lang.CN, Lang.JPN, Lang.KOR, Lang.DEU, Lang.FRA, Lang.ITA,
        Lang.SPA, Lang.ESP, Lang.PTB, Lang.RUS, Lang.POL, Lang.IND,
    };

    /// <summary>Game language codes accepted by LocManager.</summary>
    public static readonly IReadOnlyList<string> GameLanguageCodes = new[]
    {
        "eng", "zhs", "zht", "jpn", "kor", "deu", "fra", "ita",
        "spa", "esp", "ptb", "rus", "pol", "ind",
    };

    /// <summary>
    /// UI language derived from the game language. Chinese (simplified or
    /// traditional) uses the CN table; unmapped languages use English.
    /// </summary>
    public static Lang Current => DetectLanguage();


    /// <summary>Separator for short lists in the current language.</summary>
    public static string ListSeparator => Current is Lang.CN or Lang.JPN ? "、" : ", ";

    public static IReadOnlyDictionary<string, string> TextsFor(Lang lang) => lang switch
    {
        Lang.CN => CN,
        Lang.JPN => JPN,
        Lang.KOR => KOR,
        Lang.DEU => DEU,
        Lang.FRA => FRA,
        Lang.ITA => ITA,
        Lang.SPA => SPA,
        Lang.ESP => ESP,
        Lang.PTB => PTB,
        Lang.RUS => RUS,
        Lang.POL => POL,
        Lang.IND => IND,
        _ => EN,
    };

    public static string Get(string key)
    {
        if (TextsFor(Current).TryGetValue(key, out string? value))
            return value;
        return EN.TryGetValue(key, out string? fallback) ? fallback : key;
    }

    private static Lang DetectLanguage()
    {
        try
        {
            var language = LocManager.Instance?.Language;
            if (!string.IsNullOrEmpty(language))
                return FromGameCode(language);
        }
        catch
        {
            // LocManager is not initialized during very early mod startup.
        }

        try
        {
            return FromLocale(TranslationServer.GetLocale());
        }
        catch
        {
            return Lang.EN;
        }
    }

    private static Lang FromGameCode(string code) => code.ToLowerInvariant() switch
    {
        "zhs" or "zht" => Lang.CN,
        "jpn" => Lang.JPN,
        "kor" => Lang.KOR,
        "deu" => Lang.DEU,
        "fra" => Lang.FRA,
        "ita" => Lang.ITA,
        "spa" => Lang.SPA,
        "esp" => Lang.ESP,
        "ptb" => Lang.PTB,
        "rus" => Lang.RUS,
        "pol" => Lang.POL,
        "ind" => Lang.IND,
        _ => Lang.EN,
    };

    private static Lang FromLocale(string locale)
    {
        string value = locale.Replace('_', '-').ToLowerInvariant();
        if (value.StartsWith("zh", StringComparison.Ordinal)) return Lang.CN;
        if (value.StartsWith("ja", StringComparison.Ordinal)) return Lang.JPN;
        if (value.StartsWith("ko", StringComparison.Ordinal)) return Lang.KOR;
        if (value.StartsWith("de", StringComparison.Ordinal)) return Lang.DEU;
        if (value.StartsWith("fr", StringComparison.Ordinal)) return Lang.FRA;
        if (value.StartsWith("it", StringComparison.Ordinal)) return Lang.ITA;
        if (value.StartsWith("pt", StringComparison.Ordinal)) return Lang.PTB;
        if (value.StartsWith("ru", StringComparison.Ordinal)) return Lang.RUS;
        if (value.StartsWith("pl", StringComparison.Ordinal)) return Lang.POL;
        if (value.StartsWith("id", StringComparison.Ordinal)) return Lang.IND;
        if (value.StartsWith("es-419", StringComparison.Ordinal)
            || value.StartsWith("es-mx", StringComparison.Ordinal)
            || value.StartsWith("es-ar", StringComparison.Ordinal)
            || value.StartsWith("es-co", StringComparison.Ordinal)
            || value.StartsWith("es-cl", StringComparison.Ordinal)
            || value.StartsWith("es-pe", StringComparison.Ordinal))
            return Lang.ESP;
        if (value.StartsWith("es", StringComparison.Ordinal)) return Lang.SPA;
        return Lang.EN;
    }

    // ── English ─────────────────────────────────────────────
    private static readonly Dictionary<string, string> EN = new()
    {
        // ContributionPanel
        ["contrib.title"] = "Contribution Stats",
        ["contrib.last_combat"] = "Last Combat",
        ["contrib.this_combat"] = "This Combat",
        ["contrib.run_summary"] = "Run Summary",
        ["contrib.vs"] = "vs",
        ["contrib.empty_combat"] = "No combat data yet — play a card to start tracking.",
        ["contrib.empty_run"] = "No run data yet — finish a combat to populate this tab.",

        // ContributionChart
        ["chart.damage"] = "Damage",
        ["chart.defense"] = "Defense",
        ["chart.summon"] = "Summon",
        ["chart.draw"] = "Card Draw",
        ["chart.energy"] = "Energy Gained",
        ["chart.stars"] = "Stars",
        ["chart.healing"] = "Healing",
        ["chart.max_hp"] = "Max HP",
        ["chart.none"] = "  (none)",
        ["chart.self_damage_suffix"] = "self-damage",
        ["chart.pet_wasted_suffix"] = "pet-waste",
        ["chart.auto_played"] = "auto",
        ["source.pet_prefix"] = "[Pet] ",

        // Shared value formats
        ["value.time"] = "{0} min {1} s",
        ["value.wl"] = "{0} W / {1} L",

        // Melody short names for image-only third-party localisation
        ["melody.Wa"] = "Wah",
        ["melody.Cho"] = "Cho",
        ["melody.Ki"] = "Ki",
        ["melody.rest"] = "♪",

        // RitsuLib settings page
        ["settings.title"] = "Stats the Spire — Settings",
        ["settings.page_description"] = "Interface scale, feature toggles, the contribution-panel hotkey, and 90-day data cleanup. Language follows the game. Restart the game after changing the language.",
        ["settings.section_general"] = "General",
        ["settings.auto_cleanup"] = "Auto-clean contribution data older than 90 days (applies next launch)",
        ["settings.contribution_hotkey"] = "Contribution panel hotkey",
        ["settings.contribution_hotkey_desc"] = "Click to record a shortcut. The default is Ctrl+F8. Text input and the developer console suppress this hotkey.",
        ["settings.section_basic"] = "Basic Settings",
        ["settings.auto_asc"] = "Auto-match my Ascension",
        ["settings.min_asc"] = "Min Ascension:",
        ["settings.max_asc"] = "Max Ascension:",
        ["settings.min_wr"] = "Min Player Win%:",
        ["settings.version"] = "Version:",
        ["settings.ver_auto"] = "Auto (my version)",
        ["settings.ver_all"] = "All Versions",
        ["settings.br_release"] = "Release",
        ["settings.br_beta"] = "Beta",
        ["settings.sample"] = "Filtered data: {0} runs",
        ["settings.no_data"] = "No data loaded",
        ["settings.apply"] = "Apply",
        ["settings.upload"] = "Upload run data",
        ["settings.auto_update"] = "Auto-update mod",
        // Auto-update
        ["update.found"] = "New version {0} available.\n\n(current: {1})\n\nClose the game and run update.bat\nto update to the latest version.",
        ["update.ok"] = "OK",
        // PRD §3.18 — character filter (F9 + CareerStats)
        ["settings.character"] = "Data Source (Character):",
        ["settings.char_auto"] = "Auto-match current",
        ["settings.char_all"] = "All Characters",
        ["char.IRONCLAD"] = "Ironclad",
        ["char.SILENT"] = "Silent",
        ["char.DEFECT"] = "Defect",
        ["char.NECROBINDER"] = "Necrobinder",
        ["char.REGENT"] = "Regent",
        ["char.FOOL"] = "The Fool",

        // StatsLabel
        ["stats.pick"] = "Pick {0}% | Win {1}%",
        ["stats.relic"] = "Pick {0}% | Win {1}%",
        ["stats.relic_win_only"] = "Win {0}%",
        ["stats.event"] = "Chosen {0}% | Win {1}%",
        ["stats.event_pick"] = "Chosen {0}%",
        ["stats.encounter"] = "Death {0}% | Avg DMG {1}",
        ["stats.upgrade"] = "Upgrade {0}% | Win {1}%",
        ["stats.remove"] = "Remove {0}% | Win {1}%",
        ["stats.buy"] = "Buy {0}%",
        ["stats.loading"] = "Loading...",
        ["stats.no_data"] = "No data",

        // Unknown Room panel (§3.8)
        ["unknown.title"] = "Next [?] Room",
        ["unknown.subtitle"] = "Current encounter odds",
        ["unknown.relic_modified"] = "Modified by an active relic (e.g. Juzu Bracelet, Golden Compass)",
        ["room.event"] = "Event",
        ["room.monster"] = "Enemy",
        ["room.elite"] = "Elite",
        ["room.treasure"] = "Treasure",
        ["room.shop"] = "Shop",

        // Potion drop odds (§3.9)
        ["potion.title"] = "Potion Drop Chance (Next Combat)",
        ["settings.filter_section"] = "Ascension / Win Rate Filters",
        ["settings.close_to_apply"] = "Changes apply when you close this panel.",
        ["potion.subtitle"] = "Current drop odds",
        ["potion.regular"] = "Regular combat drop",
        ["potion.elite"] = "Elite combat drop",
        ["potion.pity_note"] = "Base 40%. After a potion drops, the next chance decreases by 10 percentage points. If no potion drops, the next chance increases by 10 percentage points.\nElite rooms add 12.5 percentage points. Ascension does not change potion odds. There is no reset.",

        // Card drop odds (§3.17)
        ["carddrop.title"] = "Next Base Card Reward",
        ["carddrop.subtitle_3"] = "3 cards in this group; extra reward groups excluded",
        ["carddrop.subtitle_4"] = "4 cards in this group, including Lasting Candy; extra groups excluded",
        ["carddrop.rare_count"] = "{0} rare",
        ["carddrop.at_least_one"] = "At least 1 rare",
        ["carddrop.col_regular"] = "Regular",
        ["carddrop.col_elite"] = "Elite",
        ["carddrop.boss_group"] = "Boss reward: {0} rare",
        ["carddrop.extra_groups_note"] = "Extra groups from Prayer Wheel, White Star, and The Hunt are not counted in this group;\nthey can change later odds.",
        ["carddrop.unavailable"] = "Probability unavailable",

        // Shop prices (§3.16)
        ["shop.title"] = "Shop Prices",
        ["shop.subtitle"] = "Merchant price table",
        ["shop.removal"] = "Remove a card: {0}",
        ["shop.relics"] = "Relics",
        ["shop.relic_shop"] = "Shop",
        ["shop.cards"] = "Cards",
        ["shop.potions"] = "Potions",
        ["shop.col_common"] = "Common",
        ["shop.col_uncommon"] = "Uncommon",
        ["shop.col_rare"] = "Rare",
        ["shop.discount_active"] = "Active discounts:",
        ["shop.colorless_note"] = "Colorless cards cost +15%",

        // Healing sources
        ["source.rest_site"] = "Rest Site",
        ["source.event"] = "Event",
        ["source.event_prefix"] = "[E] ",
        ["source.merchant"] = "Merchant",
        ["source.floor_regen"] = "Floor {0} Recovery",

        // Forge sub-bar labels (Regent's Sovereign Blade forge mechanic)
        ["source.forge_base"] = "Base Forge",
        ["source.forge_furnace"] = "Forge (Furnace)",
        ["source.forge_bulwark"] = "Forge (Bulwark)",
        ["source.forge_prefix"] = "Forge ({0})",

        // ModSettingsPatch
        ["mod.settings_btn"] = "Stats the Spire Settings",

        // Feature toggles (§3.14)
        ["toggle.contribution_panel"] = "Auto-open Contribution Panel after combat",
        ["toggle.card_library_stats"] = "Card Pick/Win Rate in Library",
        ["toggle.relic_stats"] = "Relic Win Rate / Delta Display",
        ["toggle.event_pick_rate"] = "Event Option Pick Rate",
        ["toggle.monster_danger"] = "Enemy Room Danger Rating",
        ["toggle.unknown_room_odds"] = "Unknown Room Encounter Odds",
        ["toggle.shop_prices"] = "Shop Price Table",
        ["toggle.intent_state_machine"] = "Enemy Intent State Machine",
        ["settings.ui_title"] = "Interface",
        ["settings.intent_panel_scale"] = "Intent Panel Size",
        ["toggle.potion_odds"] = "Potion Drop Odds",
        ["toggle.card_drop_odds"] = "Card Drop Odds",

        // ContributionPanel v2 (§3.7, §4.5)
        ["contrib.dps"] = "Avg Damage per Turn:",
        ["contrib.help_title"] = "Stats the Spire — Help",
        ["contrib.help_body"] = "Bar colors: Cards (blue), Relics (gold), Potions (green)\nHotkey: Ctrl+F8 by default; rebind it in the RitsuLib mod settings.\nDrag title bar to reposition.",
        ["contrib.help_section_colors"] = "Bar Color Legend",
        ["contrib.help_section_metrics"] = "Metric Definitions",
        ["contrib.help_color_card"] = "Card source",
        ["contrib.help_color_relic"] = "Relic source",
        ["contrib.help_color_potion"] = "Potion source",
        ["contrib.help_color_pet"] = "Pet: Osty / Wuppy",
        ["contrib.help_color_modifier"] = "Modifier bonus (Strength/Vulnerable/etc.)",
        ["contrib.help_color_attributed"] = "Attributed indirect damage (Poison/Burn ticks)",
        ["contrib.help_color_mitigate"] = "Mitigation (Weak debuff applied to enemy)",
        ["contrib.help_color_strdown"] = "Enemy strength reduction (Malaise/DarkShackles)",
        ["contrib.help_color_self"] = "Self damage (Offering/Bloodletting)",
        ["contrib.help_color_buff"] = "Buff mitigation (Buffer/Intangible)",
        ["contrib.help_color_pet_waste"] = "Pet waste (HP lost by killing Osty/Wuppy)",
        ["contrib.help_color_upgrade"] = "Upgrade bonus (extra damage/Block from upgrades)",
        ["contrib.help_color_star"] = "Stars earned (Regent)",
        ["contrib.help_color_heal"] = "Healing (HP restored)",
        ["contrib.help_color_sub"] = "Generated/transformed card sub-bar",
        ["contrib.help_upgrade"] = "UpgradeBonus: extra damage or Block from an upgraded card, credited to that card source.",
        ["contrib.help_sub"] = "Sub-bar: a card generated or transformed by another source, grouped under its origin.",
        ["contrib.help_direct"] = "DirectDamage: HP removed by the card's own attack hit",
        ["contrib.help_modifier"] = "ModifierDamage: extra HP removed because of Strength / Inflame / Vajra etc. — credited to whichever source applied the modifier",
        ["contrib.help_attributed"] = "AttributedDamage: HP removed by power ticks (Poison, Burn, Caltrops) — credited to whichever card/relic applied that power",
        ["contrib.help_block"] = "EffectiveBlock: damage absorbed by the Block stack belonging to the source card",
        ["contrib.help_mitigated"] = "MitigatedByDebuff/Buff: damage prevented by Weak / Buffer / Intangible — credited to whichever source applied that effect",
        ["contrib.help_str_reduce"] = "MitigatedByStrReduction: enemy attacks weakened because the source reduced enemy Strength",
        ["contrib.help_self"] = "SelfDamage: HP lost from Offering / Bloodletting / etc. Shown as a red bar but excluded from defense % so totals never exceed 100%.",
        ["contrib.help_pet"] = "PetAbsorbed: HP actually lost by Osty or Wuppy to absorb damage for the player; blocked and overkill damage are excluded.",
        ["contrib.help_summon"] = "Summon: Cumulative summon value credited to the source after modifiers. This is not Osty's current Max HP, not absorbed damage, and not counted in total defense.",
        ["contrib.help_pet_waste"] = "PetWasted: remaining Osty HP destroyed by Bone Shards or Sacrifice. Shown as a separate red row and subtracted from total defense.",
        ["contrib.help_energy"] = "EnergyGained: extra energy granted (or saved) by the source",
        ["contrib.help_heal"] = "HpHealed: actual HP restored, including the heal that comes with a Max HP increase",
        ["contrib.help_max_hp"] = "Max HP gain/loss: actual Max HP change. A Max HP increase also restores the same amount of current HP, so the same value can appear under Healing and Max HP; they are different metrics. Green bars show Max HP gain; red bars show Max HP loss. A Max HP loss does not change current HP unless current HP is above the new cap; then only the excess is lost.",
        ["contrib.help_draw"] = "CardsDrawn: extra cards drawn beyond the start-of-turn 5",
        ["contrib.help_stars"] = "StarsContribution: stars earned (Regent) credited to the source",
        ["contrib.help_dps"] = "DPS row = TotalDamageDealt ÷ TurnCount",
        ["contrib.help_pct"] = "Per-row % = source contribution ÷ total positive contributions of that section",
        ["contrib.help_source"] = "Data: live CombatTracker (this combat) + RunContributionAggregator (run summary)",
        ["source.untracked"] = "Unattributed",
        ["contrib.resize_hint"] = "Drag to resize",
        ["contrib.help_hotkeys"] = "Hotkey: Ctrl+F8 by default (rebind in RitsuLib settings); drag title bar to reposition",

        // Probability panels (§3.8, §3.9, §3.16, §3.17)
        ["prob.unknown_title"] = "Next [?] Room",
        ["prob.unknown_sub"] = "Current encounter odds",
        ["prob.event"] = "Event",
        ["prob.monster"] = "Enemy",
        ["prob.elite"] = "Elite",
        ["prob.shop"] = "Shop",
        ["prob.treasure"] = "Treasure",
        ["prob.potion_title"] = "Potion Chance",
        ["prob.potion_sub"] = "Cumulative drop probability",
        ["prob.potion_within"] = "Within {0}",
        ["prob.card_title"] = "Card Drops (Next Combat)",
        ["prob.card_sub"] = "Probability of at least one",
        ["prob.normal"] = "Normal",
        ["prob.elite_col"] = "Elite",
        ["prob.rare"] = "Rare",
        ["prob.uncommon"] = "Uncommon",
        ["prob.common"] = "Common",
        ["prob.shop_title"] = "Shop Prices",
        ["prob.removal_cost"] = "Card Removal:",
        ["prob.discount_note"] = "50% sale, Colorless +15%",
        ["prob.cards"] = "Cards:",
        ["prob.relics"] = "Relics:",
        ["prob.potions"] = "Potions:",

        // Intent state machine (§3.10)
        ["intent.condition"] = "Condition {0}",
        ["intent.condition_fallback"] = "Condition",
        ["monster.cond.toadpole.pos2"] = "Pos 2",
        ["monster.cond.toadpole.pos1"] = "Pos 1",
        ["monster.cond.exoskeleton.pos1"] = "Pos 1",
        ["monster.cond.exoskeleton.pos2"] = "Pos 2",
        ["monster.cond.exoskeleton.pos3"] = "Pos 3",
        ["monster.cond.exoskeleton.pos4"] = "Pos 4",
        ["monster.cond.lagavulin_matriarch.asleep"] = "Asleep",
        ["monster.cond.lagavulin_matriarch.awake"] = "Awake",
        ["monster.cond.wriggler.pos1"] = "Pos 1",
        ["monster.cond.wriggler.pos2"] = "Pos 2",
        ["monster.cond.wriggler.pos3"] = "Pos 3",
        ["monster.cond.wriggler.pos4"] = "Pos 4",
        ["monster.cond.test_subject.revived_lt2"] = "Revived <2",
        ["monster.cond.test_subject.revived_ge2"] = "Revived ≥2",
        ["monster.cond.slumbering_beetle.asleep"] = "Asleep",
        ["monster.cond.slumbering_beetle.awake"] = "Awake",
        ["monster.cond.queen.amalgam_alive"] = "Amalgam alive",
        ["monster.cond.queen.amalgam_dead"] = "Amalgam dead",
        ["monster.cond.phantasmal_gardener.pos1"] = "Pos 1",
        ["monster.cond.phantasmal_gardener.pos2"] = "Pos 2",
        ["monster.cond.phantasmal_gardener.pos3"] = "Pos 3",
        ["monster.cond.phantasmal_gardener.pos4"] = "Pos 4",
        ["monster.cond.ovicopter.can_lay"] = "Can lay egg",
        ["monster.cond.ovicopter.cannot_lay"] = "Cannot lay egg",
        ["monster.cond.myte.pos1"] = "Pos 1",
        ["monster.cond.myte.pos2"] = "Pos 2",
        ["monster.cond.living_shield.ally"] = "Has ally",
        ["monster.cond.living_shield.no_ally"] = "No ally",
        ["monster.cond.knowledge_demon.count_lt3"] = "Count <3",
        ["monster.cond.knowledge_demon.count_ge3"] = "Count ≥3",
        ["monster.cond.frog_knight.charged"] = "Beetle charged / HP≥50%",
        ["monster.cond.frog_knight.uncharged"] = "Beetle uncharged & HP<50%",
        ["monster.cond.fabricator.bots_le2"] = "Bots ≤2",
        ["monster.cond.fabricator.bots_ge3"] = "Bots ≥3",
        ["monster.cond.bowlbug_rock.unstable"] = "Unstable",
        ["monster.cond.bowlbug_rock.stable"] = "Stable",
        ["monster.cond.nibbit.alone"] = "Alone",
        ["monster.cond.nibbit.back"] = "Back",
        ["monster.cond.nibbit.front"] = "Front",
        ["monster.init.inklet.front_back"] = "Front/Back initial",
        ["monster.init.inklet.middle"] = "Middle initial",
        ["monster.init.wriggler.stunned"] = "Stunned initial",
        ["monster.init.wriggler.pos13"] = "Pos 1,3 initial",
        ["monster.init.wriggler.pos24"] = "Pos 2,4 initial",
        ["monster.init.terror_eel.hp50"] = "HP<50%",
        ["monster.init.scroll_of_biting.pos1"] = "Pos 1 initial",
        ["monster.init.scroll_of_biting.pos2"] = "Pos 2 initial",
        ["monster.init.scroll_of_biting.pos3"] = "Pos 3 initial",
        ["intent.unavailable"] = "State machine data unavailable",
        ["intent.conditional"] = "conditional",
        ["intent.initial"] = "Initial",
        ["intent.chomper_clamp_first"] = "Clamp first",
        ["intent.chomper_screech_first"] = "Screech first",
        ["intent.no_metadata"] = "(no intent metadata)",

        // Career stats (§3.11)
        ["career.title"] = "Career Statistics",
        ["career.summary_title"] = "Summary",
        ["career.character"] = "Character",
        ["career.mode_filter"] = "Game Mode",
        ["career.mode_all"] = "All",
        ["career.mode_standard"] = "Standard / Random Seed",
        ["career.mode_custom"] = "Custom Mode",
        ["career.mode_dread"] = "Dread",
        ["career.mode_blitz"] = "Blitz",
        ["career.mode_daily"] = "Daily Challenge",
        ["career.mode_multiplayer"] = "Multiplayer",
        ["career.recent_runs"] = "Recent Runs",
        ["career.recent_runs_all"] = "All",
        ["career.recent_runs_last_n"] = "Last N Runs",
        ["career.recent_runs_input_hint"] = "Number of recent runs to include",
        ["career.win_summary_card"] = "Win Rate",
        ["run_hist_btn"] = "Run Stats",
        ["run_hist_popup_title"] = "Run Statistics",
        ["career.ascension_n"] = "A{0}",
        ["career.ascension_all"] = "All Ascensions",
        ["career.asc_winloss"] = "{0} Wins/Losses",
        ["career.asc_winrate"] = "{0} Win Rate",
        ["career.min_ascension"] = "Min Ascension:",
        ["career.win_trend"] = "Win Rate Trend",
        // Round 9: column headers above ancient pool relic rows.
        ["career.col_pick_rate"] = "Pick Rate",
        ["career.col_pick_count"] = "Picks",
        ["career.col_win_rate"] = "Win Rate",
        ["career.col_delta"] = "Δ",
        ["career.last_n"] = "Last {0}",
        ["career.all"] = "All",
        ["career.death_causes"] = "Top Death Causes",
        ["career.path_stats"] = "Path Stats (per Act avg)",
        ["career.cards_gained"] = "Cards Obtained",
        ["career.cards_bought"] = "Cards Purchased",
        ["career.cards_removed"] = "Cards Removed",
        ["career.cards_upgraded"] = "Cards Upgraded",
        ["career.unknown_rooms"] = "? Rooms",
        ["career.monster_rooms"] = "Enemy Fights",
        ["career.elite_rooms"] = "Elite Fights",
        ["career.shop_rooms"] = "Shops",
        ["career.campfire_rooms"] = "Campfires",
        ["career.asc_max_streak"] = "{0} Current/Best Streak",
        ["career.ancient_title"] = "Ancient Relic Pick Rate",
        ["career.boss_title"] = "Boss Damage Taken",
        ["career.avg_damage"] = "Avg Damage:",
        ["career.death_rate"] = "Death Rate:",
        ["career.pick_rate"] = "Pick Rate",
        ["career.times"] = "Times",
        ["career.win_rate"] = "Win Rate",
        ["career.delta"] = "Delta",
        ["career.loading"] = "Loading career data...",
        ["career.no_matching_runs"] = "No runs match the current filters.",
        ["career.community_comparison"] = "Community Comparison",
        ["career.cause_abandoned"] = "Abandoned",
        ["career.act_n"] = "Act {0}",
        ["career.act_overgrowth"] = " (Overgrowth)",
        ["career.act_underdocks"] = " (Underdocks)",
        ["career.elder_select"] = "Select Elder",
        ["career.boss_select"] = "Select Boss",
        ["career.encounters"] = "encounters",
        ["career.no_data_short"] = "—",
        ["career.deck_section"] = "Deck Construction",
        ["career.deck_avg_title"] = "Per-run averages",
        ["career.avg_time"] = "Avg run time",
        ["career.avg_deck_size"] = "Avg deck size",
        ["career.avg_relics"] = "Avg relics",
        ["career.avg_types"] = "Avg card types (Attack/Skill/Power)",
        ["career.avg_rarities"] = "Avg card rarities (Common/Uncommon/Rare)",
        ["career.path_section"] = "Path Stats",
        ["ancient.pool_1"] = "Option 1 Pool",
        ["ancient.pool_2"] = "Option 2 Pool",
        ["ancient.pool_3"] = "Option 3 Pool",
        ["ancient.pool_all"] = "Pool",
        ["ancient.positive_pool"] = "Positive Pool",
        ["ancient.curse_pool"] = "Curse Pool",
        ["ancient.act_only_n"] = "(Act {0} only)",
        ["ancient.act_only_multi"] = "(Acts {0} only)",
        ["ancient.shared_act"] = "Shared",
        ["card_lib.mine"] = "Mine",
        ["card_lib.community"] = "Community",
        ["card_lib.metric"] = "Metric",
        ["card_lib.samples"] = "Run Samples",
        ["card_lib.pick_rate"] = "Pick Rate",
        ["card_lib.win_rate"] = "Win Rate",
        ["card_lib.upgrade_rate"] = "Upgrade Rate",
        ["card_lib.removal_rate"] = "Removal Rate",
        ["card_lib.buy_rate"] = "Buy Rate",

        // Run History (§3.12)
        ["runhist.ancient_relic"] = "Ancient Relic:",
        ["runhist.ancient_picks"] = "Ancient Picks",
        ["runhist.boss_damage"] = "Boss Damage:",
        ["runhist.victory"] = "VICTORY",
        ["runhist.defeat"] = "DEFEAT",
        ["runhist.floors_n"] = "{0} floors",

        // Intent state machine (§3.10)
        ["intent.subtitle"] = "Intent State Machine",
        ["intent.current"] = "Current Intent",
        ["intent.no_move"] = "(no scheduled move)",
        ["intent.no_next"] = "(terminal state)",
        ["intent.state_machine"] = "Reachable States",
        ["intent.random"] = "(random)",

        // Filter panel additions (§3.13)
        ["settings.my_data"] = "Show my data only",
        ["settings.toggles_title"] = "Feature Toggles",

        // History import dialog (§3.19)
        ["import.dialog_title"] = "Upload Historical Runs",
        ["import.dialog_desc"] = "Would you like to upload your local run history to the community stats server? This helps build better community data.\n\nThis only happens once and runs in the background.",
        ["import.confirm"] = "Upload",
        ["import.skip"] = "Skip",
        ["import.progress"] = "Uploading data... ({0}/{1})",
        ["import.progress_done"] = "Upload complete ({0} runs)",
        ["upload.run_success"] = "Run uploaded ✓",
        ["upload.run_queued"] = "Upload queued (offline)",
        ["upload.run_rejected"] = "Upload rejected (server validation)",
    };

    // ── 中文 ────────────────────────────────────────────────
    private static readonly Dictionary<string, string> CN = new()
    {
        // ContributionPanel
        ["contrib.title"] = "战斗贡献统计",
        ["contrib.last_combat"] = "上场战斗",
        ["contrib.this_combat"] = "本场战斗",
        ["contrib.run_summary"] = "本局汇总",
        ["contrib.empty_combat"] = "暂无战斗数据 — 打出一张牌后开始追踪。",
        ["contrib.empty_run"] = "暂无本局数据 — 完成一场战斗后填充。",
        ["contrib.vs"] = "对战",

        // ContributionChart
        ["chart.damage"] = "伤害",
        ["chart.defense"] = "防御",
        ["chart.summon"] = "召唤",
        ["chart.draw"] = "抽牌",
        ["chart.energy"] = "能量获取",
        ["chart.stars"] = "辉星",
        ["chart.healing"] = "治疗",
        ["chart.max_hp"] = "最大生命值",
        ["chart.none"] = "  (无)",
        ["chart.self_damage_suffix"] = "自伤",
        ["chart.pet_wasted_suffix"] = "宠物损耗",
        ["chart.auto_played"] = "自动",
        ["source.pet_prefix"] = "[宠] ",

        // 通用格式
        ["value.time"] = "{0}分钟{1}秒",
        ["value.wl"] = "{0} 胜 / {1} 负",

        // 第三方图像本地化的旋律短名
        ["melody.Wa"] = "哇",
        ["melody.Cho"] = "啾",
        ["melody.Ki"] = "叽",
        ["melody.rest"] = "♪",

        // RitsuLib 设置页
        ["settings.title"] = "Stats the Spire — 设置",
        ["settings.page_description"] = "界面缩放、功能开关、贡献面板快捷键，以及 90 天数据清理。语言自动跟随游戏，更改游戏语言后请重启游戏。",
        ["settings.section_general"] = "通用",
        ["settings.auto_cleanup"] = "自动清理 90 天前的贡献数据（下次启动生效）",
        ["settings.contribution_hotkey"] = "贡献面板快捷键",
        ["settings.contribution_hotkey_desc"] = "点击后录制快捷键。默认 Ctrl+F8。文本输入框和开发者控制台会抑制此热键。",
        ["settings.section_basic"] = "基础设置",
        ["settings.auto_asc"] = "自动匹配我的进阶",
        ["settings.min_asc"] = "最低进阶:",
        ["settings.max_asc"] = "最高进阶:",
        ["settings.min_wr"] = "最低玩家胜率:",
        ["settings.version"] = "版本:",
        ["settings.ver_auto"] = "自动（当前版本）",
        ["settings.ver_all"] = "所有版本",
        ["settings.br_release"] = "正式版",
        ["settings.br_beta"] = "beta分支",
        ["settings.sample"] = "数据范围: {0} 局",
        ["settings.no_data"] = "未加载数据",
        ["settings.apply"] = "应用",
        ["settings.upload"] = "上传游玩数据",
        ["settings.auto_update"] = "自动更新mod",
        // Auto-update
        ["update.found"] = "发现新版本 {0}。\n\n（当前版本：{1}）\n\n请关闭游戏后运行 update.bat\n更新到最新版本。",
        ["update.ok"] = "确定",
        // PRD §3.18 — 角色筛选（F9 + 个人生涯统计）
        ["settings.character"] = "数据来源（角色）:",
        ["settings.char_auto"] = "自动匹配当前角色",
        ["settings.char_all"] = "所有角色",
        ["char.IRONCLAD"] = "铁甲战士",
        ["char.SILENT"] = "沉默猎手",
        ["char.DEFECT"] = "缺陷体",
        ["char.NECROBINDER"] = "亡灵契约师",
        ["char.REGENT"] = "储君",
        ["char.FOOL"] = "愚者",

        // StatsLabel
        ["stats.pick"] = "选取 {0}% | 胜率 {1}%",
        ["stats.relic"] = "选取 {0}% | 胜率 {1}%",
        ["stats.relic_win_only"] = "胜率 {0}%",
        ["stats.event"] = "选择 {0}% | 胜率 {1}%",
        ["stats.event_pick"] = "选择率 {0}%",
        ["stats.encounter"] = "死亡 {0}% | 平均伤害 {1}",
        ["stats.upgrade"] = "升级 {0}% | 胜率 {1}%",
        ["stats.remove"] = "移除 {0}% | 胜率 {1}%",
        ["stats.buy"] = "购买 {0}%",
        ["stats.loading"] = "加载中...",
        ["stats.no_data"] = "无数据",

        // Unknown Room panel (§3.8)
        ["unknown.title"] = "下一个 [?] 房间",
        ["unknown.subtitle"] = "当前遭遇概率",
        ["unknown.relic_modified"] = "已被遗物影响（如：佛珠手链、黄金罗盘）",
        ["room.event"] = "事件",
        ["room.monster"] = "敌人",
        ["room.elite"] = "精英",
        ["room.treasure"] = "宝箱",
        ["room.shop"] = "商店",

        // Potion drop odds (§3.9)
        ["potion.title"] = "下一场战斗药水掉落概率",
        ["settings.filter_section"] = "进阶 / 胜率 筛选",
        ["settings.close_to_apply"] = "关闭此面板时自动应用更改。",
        ["potion.subtitle"] = "当前掉落概率",
        ["potion.regular"] = "普通战斗掉落",
        ["potion.elite"] = "精英战掉落",
        ["potion.pity_note"] = "基础概率 40%。掉落药水后，下次 -10 个百分点；未掉落则 +10 个百分点。\n精英战额外 +12.5 个百分点。进阶难度不改变药水概率；没有重置机制。",

        // Card drop odds (§3.17)
        ["carddrop.title"] = "下一组基础卡牌奖励",
        ["carddrop.subtitle_3"] = "本组 3 张，不含额外奖励组",
        ["carddrop.subtitle_4"] = "本组 4 张，含「吃不完的糖」，不含额外奖励组",
        ["carddrop.rare_count"] = "{0} 张稀有",
        ["carddrop.at_least_one"] = "至少 1 张稀有",
        ["carddrop.col_regular"] = "普通战斗",
        ["carddrop.col_elite"] = "精英战斗",
        ["carddrop.boss_group"] = "Boss奖励：{0} 张稀有",
        ["carddrop.extra_groups_note"] = "转经轮、白星、狩猎的奖励组未记入本组；\n它们可能改变后续偏移。",
        ["carddrop.unavailable"] = "概率不可用",

        // Shop prices (§3.16)
        ["shop.title"] = "商店价格",
        ["shop.subtitle"] = "商店价格表",
        ["shop.removal"] = "删牌费用: {0}",
        ["shop.relics"] = "遗物",
        ["shop.relic_shop"] = "商店",
        ["shop.cards"] = "卡牌",
        ["shop.potions"] = "药水",
        ["shop.col_common"] = "普通",
        ["shop.col_uncommon"] = "罕见",
        ["shop.col_rare"] = "稀有",
        ["shop.discount_active"] = "当前折扣：",
        ["shop.colorless_note"] = "无色牌价格 +15%",

        // Healing sources
        ["source.rest_site"] = "篝火休息",
        ["source.event"] = "事件",
        ["source.event_prefix"] = "[事件] ",
        ["source.merchant"] = "商人",
        ["source.floor_regen"] = "第{0}层恢复",


        // Forge sub-bar labels (储君之剑锻造机制子条)
        ["source.forge_base"] = "基础锻造",
        ["source.forge_furnace"] = "熔炉加成",
        ["source.forge_bulwark"] = "铸墙加成",
        ["source.forge_prefix"] = "锻造加成 ({0})",

        // ModSettingsPatch
        ["mod.settings_btn"] = "Stats the Spire 设置",

        // Feature toggles (§3.14)
        ["toggle.contribution_panel"] = "战斗结束后自动打开战斗贡献面板",
        ["toggle.card_library_stats"] = "卡牌选取率/胜率统计显示",
        ["toggle.relic_stats"] = "遗物胜率/胜率浮动显示",
        ["toggle.event_pick_rate"] = "事件选项选择率显示",
        ["toggle.monster_danger"] = "敌人房间危险度显示",
        ["toggle.unknown_room_odds"] = "问号房间遭遇概率显示",
        ["toggle.shop_prices"] = "商店价格显示",
        ["toggle.intent_state_machine"] = "敌人意图状态机显示",
        ["settings.ui_title"] = "界面",
        ["settings.intent_panel_scale"] = "意图面板大小",
        ["toggle.potion_odds"] = "药水掉落概率显示",
        ["toggle.card_drop_odds"] = "卡牌掉落概率显示",

        // ContributionPanel v2 (§3.7, §4.5)
        ["contrib.dps"] = "每回合平均伤害:",
        ["contrib.help_title"] = "Stats the Spire — 帮助",
        ["contrib.help_body"] = "柱状图颜色: 卡牌(蓝)、遗物(金)、药水(绿)\n打开/关闭快捷键默认 Ctrl+F8，可在 RitsuLib 模组设置中重绑定。",
        ["contrib.help_section_colors"] = "条状图颜色图例",
        ["contrib.help_section_metrics"] = "贡献指标说明",
        ["contrib.help_color_card"] = "卡牌来源",
        ["contrib.help_color_relic"] = "遗物来源",
        ["contrib.help_color_potion"] = "药水来源",
        ["contrib.help_color_pet"] = "宠物（奥斯提 / 瓦皮）",
        ["contrib.help_color_modifier"] = "修正加成（力量 / 易伤 等）",
        ["contrib.help_color_attributed"] = "归因间接伤害（中毒 / 灼伤 等状态触发）",
        ["contrib.help_color_mitigate"] = "减免（虚弱 等debuff）",
        ["contrib.help_color_strdown"] = "降低敌人力量",
        ["contrib.help_color_self"] = "自伤",
        ["contrib.help_color_buff"] = "增益减免（缓冲/无实体等阻挡）",
        ["contrib.help_color_pet_waste"] = "宠物损耗（主动击杀奥斯提/瓦皮浪费的 HP）",
        ["contrib.help_color_upgrade"] = "升级加成（升级卡牌多出的伤害/格挡）",
        ["contrib.help_color_star"] = "辉星获取（储君获得的辉星）",
        ["contrib.help_color_heal"] = "治疗（来源恢复的 HP）",
        ["contrib.help_color_sub"] = "衍生/变形卡牌子条",
        ["contrib.help_upgrade"] = "升级加成：卡牌升级后多出的伤害或格挡，归属到该卡牌来源。",
        ["contrib.help_sub"] = "子条：由其他来源生成或变形的卡牌，汇总显示在来源卡下方。",
        ["contrib.help_direct"] = "直接伤害：卡牌本身打出造成的 HP 损失",
        ["contrib.help_modifier"] = "修正伤害：因力量/敏捷等修正而多出的伤害 — 归属到施加该修正的来源",
        ["contrib.help_attributed"] = "归因伤害：状态触发（中毒、灼伤）造成的伤害 — 归属到施加该状态的来源",
        ["contrib.help_block"] = "有效格挡：被来源卡的格挡叠加吸收的伤害",
        ["contrib.help_mitigated"] = "减免：被虚弱 / 缓冲 / 无实体 等阻挡的伤害 — 归属到施加该效果的来源",
        ["contrib.help_str_reduce"] = "降低敌人力量：因削减敌人力量而少受到的伤害 — 归属降低力量的来源",
        ["contrib.help_self"] = "自伤：祭品/放血等造成的 HP 损失。显示为红条，但不计入防御贡献百分比。",
        ["contrib.help_pet"] = "宠物吸收：奥斯提或瓦皮替玩家承受伤害时实际失去的 HP；不含格挡和溢出伤害。",
        ["contrib.help_summon"] = "召唤：来源在修正后累计记录的召唤值；不等于奥斯提当前最大生命值，不是吸收伤害，不计入防御总量。",
        ["contrib.help_pet_waste"] = "宠物损耗：碎骨或牺牲主动击杀奥斯提时浪费的剩余 HP；显示为独立红条，并从防御总量扣除。",
        ["contrib.help_energy"] = "能量获取：额外获得（或节省）的能量 — 归属到获取能量或节省能量的来源",
        ["contrib.help_heal"] = "HP 治疗：来源实际恢复的 HP，包括最大生命值增加时同步恢复的等量当前 HP",
        ["contrib.help_max_hp"] = "最大生命值增加/减少：实际最大生命值变化。最大生命值增加会同时恢复等量当前 HP，因此同一数值会同时出现在「治疗」和「最大生命值」；两者是不同指标。绿色条表示最大生命值增加，红色条表示最大生命值减少。最大生命值减少不会改变当前生命值；只有当前生命值高于新上限时，才会扣掉超出的部分。",
        ["contrib.help_draw"] = "抽牌：超出回合开始 5 张以外的所有额外抽牌 — 归属抽牌的来源",
        ["contrib.help_stars"] = "辉星贡献：来源累积的辉星点数 — 归属获取辉星的来源",
        ["contrib.help_dps"] = "每回合伤害 = 总伤害 ÷ 回合数",
        ["contrib.help_pct"] = "每行 % = 该来源贡献 ÷ 该分区所有正向贡献之和",
        ["contrib.help_source"] = "数据来源：实时 CombatTracker（本场战斗）+ RunContributionAggregator（本局汇总）",
        ["source.untracked"] = "未归因",
        ["contrib.resize_hint"] = "拖动以调整面板大小",
        ["contrib.help_hotkeys"] = "打开/关闭快捷键默认 Ctrl+F8（可在 RitsuLib 设置中重绑定）",

        // Probability panels (§3.8, §3.9, §3.16, §3.17)
        ["prob.unknown_title"] = "下一个 [?] 房间",
        ["prob.unknown_sub"] = "当前遭遇概率",
        ["prob.event"] = "事件",
        ["prob.monster"] = "敌人",
        ["prob.elite"] = "精英",
        ["prob.shop"] = "商店",
        ["prob.treasure"] = "宝箱",
        ["prob.potion_title"] = "药水掉落概率",
        ["prob.potion_sub"] = "多场累计概率",
        ["prob.potion_within"] = "{0} 场内",
        ["prob.card_title"] = "卡牌掉落（下场战斗）",
        ["prob.card_sub"] = "至少出现一张的概率",
        ["prob.normal"] = "普通",
        ["prob.elite_col"] = "精英",
        ["prob.rare"] = "稀有",
        ["prob.uncommon"] = "罕见",
        ["prob.common"] = "普通",
        ["prob.shop_title"] = "商店价格",
        ["prob.removal_cost"] = "删牌费用:",
        ["prob.discount_note"] = "打折50%, 无色牌贵15%",
        ["prob.cards"] = "卡牌:",
        ["prob.relics"] = "遗物:",
        ["prob.potions"] = "药水:",

        // Intent state machine (§3.10)
        ["intent.condition"] = "条件{0}",
        ["intent.condition_fallback"] = "条件",
        ["monster.cond.toadpole.pos2"] = "2号位",
        ["monster.cond.toadpole.pos1"] = "1号位",
        ["monster.cond.exoskeleton.pos1"] = "1号位",
        ["monster.cond.exoskeleton.pos2"] = "2号位",
        ["monster.cond.exoskeleton.pos3"] = "3号位",
        ["monster.cond.exoskeleton.pos4"] = "4号位",
        ["monster.cond.lagavulin_matriarch.asleep"] = "睡眠中",
        ["monster.cond.lagavulin_matriarch.awake"] = "已苏醒",
        ["monster.cond.wriggler.pos1"] = "1号位",
        ["monster.cond.wriggler.pos2"] = "2号位",
        ["monster.cond.wriggler.pos3"] = "3号位",
        ["monster.cond.wriggler.pos4"] = "4号位",
        ["monster.cond.test_subject.revived_lt2"] = "复活<2次",
        ["monster.cond.test_subject.revived_ge2"] = "复活≥2次",
        ["monster.cond.slumbering_beetle.asleep"] = "沉睡中",
        ["monster.cond.slumbering_beetle.awake"] = "已苏醒",
        ["monster.cond.queen.amalgam_alive"] = "组合体存活",
        ["monster.cond.queen.amalgam_dead"] = "组合体已死亡",
        ["monster.cond.phantasmal_gardener.pos1"] = "1号位",
        ["monster.cond.phantasmal_gardener.pos2"] = "2号位",
        ["monster.cond.phantasmal_gardener.pos3"] = "3号位",
        ["monster.cond.phantasmal_gardener.pos4"] = "4号位",
        ["monster.cond.ovicopter.can_lay"] = "可产蛋",
        ["monster.cond.ovicopter.cannot_lay"] = "无法产蛋",
        ["monster.cond.myte.pos1"] = "1号位",
        ["monster.cond.myte.pos2"] = "2号位",
        ["monster.cond.living_shield.ally"] = "有友军",
        ["monster.cond.living_shield.no_ally"] = "无友军",
        ["monster.cond.knowledge_demon.count_lt3"] = "计数<3",
        ["monster.cond.knowledge_demon.count_ge3"] = "计数≥3",
        ["monster.cond.frog_knight.charged"] = "甲虫已充能或HP≥50%",
        ["monster.cond.frog_knight.uncharged"] = "甲虫未充能且HP<50%",
        ["monster.cond.fabricator.bots_le2"] = "机器人≤2只",
        ["monster.cond.fabricator.bots_ge3"] = "机器人≥3只",
        ["monster.cond.bowlbug_rock.unstable"] = "失衡",
        ["monster.cond.bowlbug_rock.stable"] = "平衡",
        ["monster.cond.nibbit.alone"] = "独自一人",
        ["monster.cond.nibbit.back"] = "背面",
        ["monster.cond.nibbit.front"] = "正面",
        ["monster.init.inklet.front_back"] = "前排/后排初始",
        ["monster.init.inklet.middle"] = "中间初始",
        ["monster.init.wriggler.stunned"] = "击晕状态初始",
        ["monster.init.wriggler.pos13"] = "1号位、3号位初始",
        ["monster.init.wriggler.pos24"] = "2号位、4号位初始",
        ["monster.init.terror_eel.hp50"] = "HP<50%时",
        ["monster.init.scroll_of_biting.pos1"] = "1号位初始",
        ["monster.init.scroll_of_biting.pos2"] = "2号位初始",
        ["monster.init.scroll_of_biting.pos3"] = "3号位初始",
        ["intent.unavailable"] = "状态机数据不可用",
        ["intent.conditional"] = "条件",
        ["intent.initial"] = "初始",
        ["intent.chomper_clamp_first"] = "先猛夹",
        ["intent.chomper_screech_first"] = "先尖叫",
        ["intent.no_metadata"] = "(无意图元数据)",

        // Career stats (§3.11)
        ["career.title"] = "个人生涯统计",
        ["career.summary_title"] = "数据汇总",
        ["career.character"] = "角色",
        ["career.mode_filter"] = "对局模式",
        ["career.mode_all"] = "全部",
        ["career.mode_standard"] = "随机种子",
        ["career.mode_custom"] = "自定义模式",
        ["career.mode_dread"] = "恐惧",
        ["career.mode_blitz"] = "极速",
        ["career.mode_daily"] = "每日挑战",
        ["career.mode_multiplayer"] = "多人模式",
        ["career.recent_runs"] = "最近对局",
        ["career.recent_runs_all"] = "全部",
        ["career.recent_runs_last_n"] = "最近N局（输入数字）",
        ["career.recent_runs_input_hint"] = "输入最近对局数",
        ["career.win_summary_card"] = "胜率汇总",
        ["run_hist_btn"] = "本局统计",
        ["run_hist_popup_title"] = "本局统计",
        ["career.ascension_n"] = "进阶{0}",
        ["career.ascension_all"] = "全部进阶",
        ["career.asc_winloss"] = "{0} 胜利/失败",
        ["career.asc_winrate"] = "{0} 胜率",
        ["career.min_ascension"] = "最低进阶:",
        ["career.win_trend"] = "胜率趋势",
        // Round 9: column headers above ancient pool relic rows.
        ["career.col_pick_rate"] = "选取率",
        ["career.col_pick_count"] = "选取次数",
        ["career.col_win_rate"] = "胜率",
        ["career.col_delta"] = "胜率浮动",
        ["career.last_n"] = "最近 {0} 局",
        ["career.all"] = "全部",
        ["career.death_causes"] = "死因排行",
        ["career.path_stats"] = "路线统计（每 Act 平均）",
        ["career.cards_gained"] = "获取卡牌",
        ["career.cards_bought"] = "购买卡牌",
        ["career.cards_removed"] = "删除卡牌",
        ["career.cards_upgraded"] = "升级卡牌",
        ["career.unknown_rooms"] = "? 房间数",
        ["career.monster_rooms"] = "敌人战斗数",
        ["career.elite_rooms"] = "精英战斗数",
        ["career.shop_rooms"] = "商店数",
        ["career.campfire_rooms"] = "火堆数",
        ["career.asc_max_streak"] = "{0} 当前/最高连胜",
        ["career.ancient_title"] = "先古遗物选择率",
        ["career.boss_title"] = "Boss 战损",
        ["career.avg_damage"] = "平均战损:",
        ["career.death_rate"] = "死亡率:",
        ["career.pick_rate"] = "选择率",
        ["career.times"] = "次数",
        ["career.win_rate"] = "胜率",
        ["career.delta"] = "浮动",
        ["career.loading"] = "加载生涯数据中...",
        ["career.no_matching_runs"] = "没有符合当前筛选条件的对局。",
        ["career.community_comparison"] = "社区对比",
        ["career.cause_abandoned"] = "中途放弃",
        ["career.act_n"] = "第{0}幕",
        ["career.act_overgrowth"] = "（密林）",
        ["career.act_underdocks"] = "（暗港）",
        ["career.elder_select"] = "选择先古之民",
        ["career.boss_select"] = "选择 Boss",
        ["career.encounters"] = "遭遇次数",
        ["career.no_data_short"] = "—",
        ["career.deck_section"] = "卡组构筑",
        ["career.deck_avg_title"] = "生涯平均",
        ["career.avg_time"] = "平均用时",
        ["career.avg_deck_size"] = "平均卡组大小",
        ["career.avg_relics"] = "平均遗物数量",
        ["career.avg_types"] = "平均卡牌类型（攻击/技能/能力）",
        ["career.avg_rarities"] = "平均卡牌稀有度（普通/罕见/稀有）",
        ["career.path_section"] = "路线统计",
        ["ancient.pool_1"] = "选项一池",
        ["ancient.pool_2"] = "选项二池",
        ["ancient.pool_3"] = "选项三池",
        ["ancient.pool_all"] = "通用池",
        ["ancient.positive_pool"] = "正面遗物池",
        ["ancient.curse_pool"] = "诅咒遗物池",
        ["ancient.act_only_n"] = "（只在第{0}幕出现）",
        ["ancient.act_only_multi"] = "（只在第{0}幕出现）",
        ["ancient.shared_act"] = "共享",
        ["card_lib.mine"] = "我的",
        ["card_lib.community"] = "社区",
        ["card_lib.metric"] = "指标",
        ["card_lib.samples"] = "对局样本数",
        ["card_lib.pick_rate"] = "选取率",
        ["card_lib.win_rate"] = "胜率",
        ["card_lib.upgrade_rate"] = "升级率",
        ["card_lib.removal_rate"] = "删除率",
        ["card_lib.buy_rate"] = "购买率",

        // Run History (§3.12)
        ["runhist.ancient_relic"] = "先古遗物:",
        ["runhist.ancient_picks"] = "先古遗物选取",
        ["runhist.boss_damage"] = "Boss 战损:",
        ["runhist.victory"] = "胜利",
        ["runhist.defeat"] = "失败",
        ["runhist.floors_n"] = "第{0}层",

        // Intent state machine (§3.10)
        ["intent.subtitle"] = "意图状态机",
        ["intent.current"] = "当前意图",
        ["intent.no_move"] = "(暂无意图)",
        ["intent.no_next"] = "(无后继状态)",
        ["intent.state_machine"] = "状态分支",
        ["intent.random"] = "(随机)",

        // Filter panel additions (§3.13)
        ["settings.my_data"] = "仅显示我的数据",
        ["settings.toggles_title"] = "功能开关",

        // History import dialog (§3.19)
        ["import.dialog_title"] = "上传历史记录",
        ["import.dialog_desc"] = "是否将你的本地历史对局数据上传至社区统计服务器？这有助于丰富社区数据。\n\n此操作仅执行一次，且在后台完成。",
        ["import.confirm"] = "确认上传",
        ["import.skip"] = "跳过",
        ["import.progress"] = "上传数据中... ({0}/{1})",
        ["import.progress_done"] = "上传完成 ({0} 局)",
        ["upload.run_success"] = "本局数据已上传 ✓",
        ["upload.run_queued"] = "上传已排队（离线）",
        ["upload.run_rejected"] = "上传被拒绝（服务器校验失败）",
    };
}
