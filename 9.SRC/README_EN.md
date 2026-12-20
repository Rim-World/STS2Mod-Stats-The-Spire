# Stats the Spire (Local Edition) — STS2 Data Analysis Mod

**Version**: 1.20.0
**For**: Slay the Spire 2 v0.111.1 and v0.115.0. v0.113.1 and v0.114.0 are retained as historical evidence only and are not current acceptance targets.
**Dependency**: A complete `STS2-RitsuLib 0.6.21` or newer compatible installation is required; use the compat variant for the running game branch
**Dependency note**: RitsuLib may send its own telemetry to its author; this mod makes no network requests. Manage telemetry in the RitsuLib settings.
**Type**: Info display only, no gameplay impact. This mod uses no network and is fully offline.

---

## What Does This Mod Do?

Stats the Spire (Local Edition) is a pure offline data analysis tool for Slay the Spire 2. It displays potion drop chances, enemy intent state machines, in-combat contribution breakdowns, career statistics from your run history, and more to help you make better decisions during your climb.

**No network. No server. All data is local.**

---

## Feature Overview

**Interface Language**

The interface follows the game language. It supports 14 game language codes with 13 interface text sets: English; Simplified and Traditional Chinese (sharing the Chinese interface); Japanese; Korean; German; French; Italian; Spanish (Spain); Spanish (Latin America); Brazilian Portuguese; Russian; Polish; Indonesian. Turkish, Thai, and Arabic currently use English. Restart the game after changing its language.

### Infomod — In-Run Information

**Potion Chance Tracker**

An indicator on the top bar tracks your current potion drop chance. Hover over it to see the elite combat drop chance; White Beast Statue shows 100%.

**Unknown Room Preview**

Hover over unvisited unknown rooms to see the full probability list of what the next unknown room encounter could be. Relics that affect unknown room encounter chances are factored into the calculation.

**Card Drop Chance**

An indicator on the top bar shows the rare-count distribution for the next base card reward: 0 to N rare cards and at least 1 rare. The default group has 3 cards. Lasting Candy adds a fourth power card on its triggering combat; that card uses the base rarity table. Extra reward groups from Prayer Wheel, White Star, and The Hunt are not counted in this group. Boss rewards show 100% rare; Blitz hides the indicator.

**Shop Prices**

Hover over unvisited shop rooms to see expected prices at the next shop, including Common, Uncommon, Rare, and Shop-rarity relics. Prices are color-coded so you can easily tell whether you can afford a given item with your current gold. Relics that affect shop prices are factored into the price calculation.

### Intent Graph — Monster AI Visualization

Displays monster intents as a state machine. Hover over a monster to view its intent state machine. Multi-hit attack icons use total damage; initial branches use the actual slot or encounter variant.

**Intent** — Shows what the monster will do next turn.

**Intent Group** — A group of intents enclosed in a blue box, representing all possible actions the monster may take next turn. Top-left: probability. Top-right: the maximum number of consecutive uses for this intent.

**Intent Transitions** — Always starts from the "Initial" intent. On the following turn, follows the yellow arrows to the next intent or intent group.

### Combat Contribution Chart

**Off by default** (since 1.15.2). Enable **Auto-open Contribution Panel after combat** in the RitsuLib settings to show the current combat automatically after each combat. Press `Ctrl+F8` to open or close the panel at any time. The panel shows the contribution of every card, relic, and potion during that combat:

```
Vs. Gremlin Nob
────────────────────────────
Damage
  Strike     x3  ████████████████  64  (42%)
  Bash       x1  ██████████  40  (26%)
  [R] Vajra       █████  20  (13%)      ← Relic contribution
  [P] Fire Potion ████  16  (10%)       ← Potion contribution
────────────────────────────
Defense
  Defend     x3  ████████████  30  (60%)
  [R] Orichalcum  ██████  15  (30%)
────────────────────────────
Card Draw
  Battle Trance x1 ████████████  3  (75%)
  [R] Bag          ████  1  (25%)
────────────────────────────
Energy Gained
  Bloodletting x1 ████████████  2  (100%)
```

**Max HP** appears in both **This Combat** and **Run Summary** when the current view has a change; **Healing** appears only in **Run Summary**. A Max HP increase also restores the same amount of current HP, so the same number appears in both Healing and Max HP; they are different metrics.

**Summon**: The Osty **Summon** section appears only when summon records exist. It lists each source's **cumulative modified summon value** for cards, relics, potions, and powers. This value is not Osty's current Max HP, not the damage Osty absorbed, and not included in the defense total.

**Osty absorption and pet waste**: Damage taken by Osty for the player is combined into one **Osty** total in Defense. Child-row absorption in old records is aggregated for display without rewriting old files. Remaining HP lost when Bone Shards or Sacrifice kills Osty appears as **Pet Waste**.

**Highlights**:
- Cards, relics, potions mixed and sorted together in one chart
- **Indirect damage tracking**: poison, Vulnerable bonus damage etc. attributed to the card that applied the effect
- **Modifier attribution**: Strength, Vulnerable bonuses etc. attributed to the source that provided the modifier
- **Defense tracking**: FIFO block attribution + Dexterity bonus + Weak mitigation + Buffer/Intangible mitigation
- **Card draw / energy** displayed independently per source
- **Potion contributions** correctly attributed
- **Sub-bars**: transformed/generated cards displayed as indented sub-bars under their source card
- **Upgrade contributions**: in-combat upgrade bonuses shown as orange segments
- **Max HP changes**: actual Max HP gains and losses from cards, potions, relics, events, and modifiers; shown as `+N`, `-N`, or `+N / -M`
- **Summon and pet stats**: a separate Summon section lists cumulative modified summon values by source; Osty absorption is shown as one Defense total; pet waste has its own row
- **Real-time updates**: open the panel during combat to see live contribution data

#### Detailed Contribution Rules

The combat contribution panel shows exactly how much each card, relic, and potion contributed during a combat. Every effect is tracked and attributed to **the original card (or relic, or potion) that produced it**.

##### How Damage Is Assigned

**Direct damage** goes to the card that dealt it.

**Strength bonus** does NOT go to the attack card — it goes to the card that gave you the Strength.

**Vulnerable bonus** follows the same logic. The extra damage from Vulnerable is attributed to the card that applied Vulnerable.

**Multiple sources stack proportionally**.

**Poison, Thorns, Flame Barrier, and other indirect damage** are attributed to the card that originally applied the power.

##### How Defense Is Calculated

Damage is reduced through five layers, applied in order:
1. **Reduce enemy Strength** — credited to the card that reduced Strength
2. **Debuffs on the enemy** (Weak, etc.) — credited to the source that applied the debuff
3. **Intangible** — credited to the source that applied Intangible
4. **Block** — consumed FIFO (first-generated, first-consumed)
5. **Buffer** — credited to the source that applied Buffer

These five layers describe Block and damage reduction. Pet HP used to absorb damage is not Block and is recorded separately as pet absorption. Osty absorption is combined into one **Osty** total in the run Defense section.

##### Other Rules

- **Self-damage**: shown as a red segment in the Defense section, excluded from percentage calculation
- **In-combat upgrades**: extra damage/block goes to the upgrade source, shown as orange segments
- **Orb attribution**: passive damage belongs to the orb's creator; extra evokes go to the evoker

##### Color Legend

The table below lists common colours. The in-game `?` help is the complete reference for all 15 legend rows (14 colour values).

| Color | Meaning |
|---|---|
| **Blue** | Direct damage / direct block |
| **Purple** | Modifier bonus (Strength, Vulnerable, Dexterity, etc.) |
| **Orange** | Upgrade bonus (e.g., Armaments upgrading other cards) |
| **Red** | Self-damage / Max HP loss |
| **Gold bar** | Relic contribution |
| **Cyan bar** | Potion contribution |
| **Green bar** | Healing contribution / Max HP gain |

### Global Contribution Summary

Press **Ctrl+F8** anytime to open the contribution panel, with two tabs:

| Tab | Content |
|------|------|
| **This Combat** | Detailed contributions from the current (or most recent) combat |
| **Run Summary** | Cumulative contributions across all combats this run |

### Personal Career Statistics

Go to **Compendium → Character Data → Personal Career Stats** to see aggregated data from all your local RunHistory:

- **Win rate summary cards**: data range / ascension W-L / ascension win rate / highest win streak
- **Win rate trend**: rolling win rate over last 10 / 50 / 100 / all runs
- **Death cause ranking**: Top causes of death by encounter
- **Deck building + Path stats**: per-Act averages for cards obtained / bought / removed / upgraded, plus monster / elite / ? room / shop / rest site counts
- **Ancient relic pick rates**: grouped by Elder, with pick rate / pick count / win rate / win rate delta for each pool
- **Boss damage taken**: average HP loss + death rate for all act bosses
- Character filter: all characters / single character

### Run History Single-Run Stats

In **Run History details**, click the **Run Stats** button. Two windows open side by side:

- Left: character · ascension · floor · victory/defeat
- Left: deck building / path stats (per-Act tables)
- Left: ancient relic picks
- Left: boss damage taken
- Right: contribution stats for every combat in this run
- Both windows have equal width and are centered. The right close button closes both windows; Esc and the dim layer also close them.

### Card Library & Relic Collection Personal Stats

In **Compendium → Card Library / Relic Collection**, each card or relic's detail panel shows your personal sample size + pick rate + win rate + upgrade rate + removal rate + buy rate, aggregated from your local run history.

---

## Hotkeys

| Hotkey | Function |
|--------|----------|
| **Ctrl+F8** | Toggle the contribution panel by default; rebind it in the RitsuLib settings |

---

## Settings Page (RitsuLib)

RitsuLib provides the settings page. Open it from the main menu, run pause, or combat pause. The F7 custom panel was removed. The interface language always follows the game; there is no separate language option. Restart the game after changing its language.

| Setting | Description |
|--------|-------------|
| **Intent panel scale** | 0.5× to 1.25× |
| **Feature Toggles** | Enable/disable 8 sub-features; **Auto-open Contribution Panel after combat** is off by default |
| **Contribution panel hotkey** | Default Ctrl+F8; click to record a new shortcut; text input and the developer console suppress it |
| **Auto-clean** | Enabled by default; removes contribution data older than 90 days at startup; turning it off keeps all data; applies next launch |

---

## Data Storage Location

```
%AppData%/sts2_community_stats/
├── contributions/
│   └── {StartTime}_{seed}/            # One directory per run
│       ├── meta.json
│       ├── combat_{floor}_{sequence}.json
│       ├── summary.json
│       ├── live.json
│       ├── shop_purchases.json
│       └── shop_offers.json
├── cache/                             # Career-statistics cache; rebuildable
└── mod_prefs.json                     # Mod settings
```

Files from 1.4.4 and earlier named `{seed}_*.json` are read as a legacy fallback. They are not moved or renamed. Two consecutive seed-61111 runs were verified on v0.113.1; v0.111.1 was verified with seed 91111 in a StartTime-keyed directory.

Auto-clean is on by default. At startup, contribution directories and legacy flat files older than 90 days are removed. Runs referenced by `current_run.save` and `current_run_mp.save` are protected. Turn off **Auto-clean** in the RitsuLib settings to keep all data. The setting is stored as `auto_cleanup` in `mod_prefs.json`.

---

## Installation

1. Install the complete `STS2-RitsuLib` mod folder under `mods/` (0.6.21 or newer compatible). Copying only the root DLL is not enough.
2. Download `sts2_statsthespire_local-1.20.0.zip` from [GitHub Release v1.20.0](https://github.com/Rim-World/STS2Mod-Stats-The-Spire/releases/tag/v1.20.0) and extract it into the game directory's `mods/` folder. The archive contains one top-level `sts2_statsthespire_local/` folder with the DLL, PCK, manifest, settings, READMEs, and LICENSE.
3. Launch the game. The manifest dependency loads RitsuLib first.

The release page also keeps the seven files as separate assets. If you download them individually, create `mods/sts2_statsthespire_local/` and put all seven files in it.

> **Keep one copy only.** The local build and the old Workshop build share the ID `sts2_statsthespire_local`. Unsubscribe from or disable the Workshop copy first. Unchecking the local copy does not disable the Workshop copy.

### File Structure

```
mods/sts2_statsthespire_local/
├── manifest.json                      # Mod metadata
├── settings.cfg                       # Shipped configuration
├── sts2_statsthespire_local.dll       # Mod main program
├── sts2_statsthespire_local.pck       # Mod info-page cover asset
├── README_EN.md                       # This document
├── README_ZH.md                       # Chinese documentation
└── LICENSE                            # MITNC-1.0 License (new and modified code)

mods/STS2-RitsuLib/                    # Installed separately by the player
├── STS2-RitsuLib.dll
├── shared/
├── compat/
├── assets.zip
└── mod_manifest.json
```

---

## FAQ

**Q: Does this mod affect gameplay balance?**
A: No. The mod is marked `affects_gameplay: false` and only displays information.

**Q: Does this mod require internet?**
A: No. This is the Local Edition — all data comes from your local run history. No network connection is ever used.

**Q: Why does personal data show 0 samples?**
A: You may not have enough run history yet. Play more runs and the data will accumulate. The mod analyzes your saved `.run` files.

---

## Version Compatibility

This build targets Slay the Spire 2 v0.111.1 (default) and v0.115.0 (public beta), and requires RitsuLib 0.6.21 or a newer compatible version. v0.113.1 and v0.114.0 are retained as historical evidence only and are not current acceptance targets.

Main 1.20.0 changes: value-modifier hand draw covers vanilla and third-party `ModifyHandDraw`/`ModifyHandDrawLate`, including signed net modifiers and multi-source splits; summon values are cumulative modified summon values recorded at the `Hook.AfterSummon` boundary; automatic patching only skips this mod's own patches and reports failures, shared patches, and inherited gaps; legacy absorption normalization lives in a shared display view. 1.19.0 condenses Osty absorption into one Defense total and adds a separate Summon section. 1.17.1 fixes the Dingy Dagger name showing the raw ID. 1.17.0 adds Max HP gain/loss tracking. 1.16.0 adds support for v0.115.0 and RitsuLib 0.6.21.

See `3.DOCS/084-R` in the project repository for validation results and limits. See `CHANGELOG.md` and `7.ChangeLog/` for per-version changes and historical scope.

## License and authorization

- Source baseline: `https://github.com/reddots1453/STS2mod-Stats_the_Spire`.
- Original author: `reddots1453`.
- Code added or modified in this maintenance repository is released under the [MITNC-1.0 (MIT + No Claude)](https://github.com/the-shop/mitnc) license. The full text is in [LICENSE](LICENSE). This source-available license is based on MIT-style terms, excludes Anthropic, PBC and its affiliates, and requires derivative works to retain the same exclusion; it is not an OSI-approved open-source license.
- The upstream repository has no declared license. The MITNC-1.0 grant covers only code added or modified in this maintenance repository, not upstream code.
- Upstream source and author attribution are retained.
