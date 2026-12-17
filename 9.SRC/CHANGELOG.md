# Changelog

本文件遵循 Keep a Changelog。项目级版本日志见 `../7.ChangeLog/`。

## [Unreleased]

### Changed
- GitHub Release `v1.20.0` now includes `sts2_statsthespire_local-1.20.0.zip` with one top-level `sts2_statsthespire_local/` folder and the seven installation files. The Chinese and English READMEs and the release notes now describe the ZIP installation; the seven loose release files remain available. Mod binaries, manifest, settings, and version are unchanged (2026-12-17).

## [1.20.0] - 2026-12-15

### Added
- Value-modifier hand draw now records every loaded `ModifyHandDraw`/`ModifyHandDrawLate` override (vanilla and third-party), including `Pendulum`, `Fiddle`, `STS1Port.Sts1BrutalityPower`, and `Hermit.FatalDesirePower`.
- Positive and negative hand-draw modifiers are settled against the actual number of extra cards drawn. Unplanned extra cards such as `Innate` cards are reported as `UNTRACKED`.
- Automatic patch diagnostics report candidate counts, installed patches, failures, shared patches, inherited official hook gaps, and elapsed time. Failed patches are retried at the next combat setup.
- ADR-019, ADR-020, and ADR-021 document the hand-draw adapter, summon accounting boundary, and automatic-patch skip policy.

### Changed
- `PetSummoned` now means **cumulative modified summon value**. Each successful summon records the final `Hook.ModifySummonAmount` result; it does not claim to equal the current Max HP or a Max HP delta.
- Summon source weights are captured before the modifier runs and allocated exactly once at the `Hook.AfterSummon` boundary. Zero, fractional, raised, cancelled, or failed summons no longer create ghost records.
- `SicEmPower` summons resolve to the card that applied the debuff (`SIC_EM`) instead of falling back to `SIC_EM_POWER`.
- Proportional allocation uses the largest-remainder method. Hand-draw modifiers and effect-hook draws from multi-source powers are split by recorded source amounts.
- Legacy `OSTY` child-row absorption is normalized by the shared `ContributionDisplayViews.BuildDefenseView`; the chart no longer owns that logic.
- Summon help text in all 13 interface languages explains cumulative modified summon values.
- The LIFO HP stack and the obsolete `OnOstyKilled(bool)` overload are removed. `PetWasted` uses only the `Osty.CurrentHp` value at the kill boundary.
- Version is now 1.20.0 in the assembly, manifest, settings, and ModConfig.

### Fixed
- Removing the hand-draw whitelist patches briefly also removed the `Hook.AfterEnergyReset` energy attribution that lived in the same class. `EnergyResetAttributionPatch` now owns that logic again, so per-turn energy from `WhisperingEarring`, `DemesnePower`, `FriendshipPower`, `PyrePower`, and `ModifyMaxEnergy` relics stays in `EnergyGained`.
- Third-party `ModifyHandDraw` implementations and vanilla `Pendulum` were missing from `CardsDrawn`.
- Negative hand-draw modifiers were discarded, causing positive sources to receive stale credit.
- A hook that already had another mod's prefix/postfix was skipped without diagnostics; now only this mod's own context patch counts as already installed.
- `SicEmPower` summons were attributed to the power row rather than the real card.
- Async `OstyCmd.Summon` postfixes and UI preview calls could capture the wrong summon value.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors; 856,576 bytes; SHA-256 `dd7a412b60582ef497d62d150d210e82ebec3fad1ec4a4406d768fbdc4b3e6b4` for both builds.
- v0.115.0 `ReviewFixProbe`: 70 PASS, 0 FAIL. v0.115.0 complete AutoSlayer regression and independent verification are recorded in `../3.DOCS/083-R-082R审阅修复与独立验证报告.md`.
- v0.111.1 runtime (2026-12-15, game downgraded by user): headless load and profile ready; `ReviewFixProbe` 64 PASS / 0 FAIL / 4 SKIP; `HelpProbe` PASS; adapted independent audit probe 19 PASS / 0 FAIL / 1 SKIP; `ResidualRiskProbe` 35 PASS / 0 FAIL / 1 SKIP; `SummonChartProbe` rerun PASS. Complete AutoSlayer seed 71401 defeated all three act bosses and ended at floor 49 when AutoSlay's max-floor guard abandoned the run (`victory=False`, `abandoned=True`, `EXIT=0`, no mod exceptions). Details are in `../3.DOCS/084-R-1.20.0-v0.111.1运行验证与三条残余限制说明.md`.
- User visual acceptance (2026-12-15): the owner accepted the help panel, the combat contribution panel, and all displayed items and attribution as correct. The owner also confirmed on 2026-12-15 that the three residual limits stay as designed: inherited official-hook gaps are diagnostic only; fractional hand-draw modifiers round up per model (actual card draws are integer-only); abstract third-party base classes and generic definitions are not adapted separately.
- Remaining unverified coverage: real Necrobinder end-to-end play, a natural `ModifyHandDrawLate` sample, the real Loadout settings page, and multiplayer source isolation. These exploratory gaps do not block acceptance; see `../3.DOCS/084-R-1.20.0-v0.111.1运行验证与三条残余限制说明.md`.

## [1.19.0] - 2026-12-15

### Added
- `PetSummoned` records the actual Max HP added to Osty by each card, relic, potion, or power source.
- A separate Summon section appears between Defense and Card Draw when summon data exists. It uses the existing pet green and does not add a new legend colour.
- `chart.summon` and `contrib.help_summon` are available in all 13 interface languages.

### Changed
- Osty absorption now writes only to the `OSTY` parent `PetAbsorbed`. It is no longer split across summon-source child rows.
- Legacy child-row `PetAbsorbed` values are aggregated into the `OSTY` row by a display-only view. Old JSON files are not rewritten or double-counted.
- Summon amounts use the actual `Hook.ModifySummonAmount` result. `OstyCmd.Summon` is async, so the patch captures the value in the synchronous hook postfix instead of reading a Task result.
- Summon values never enter `TotalDefense`, its percentage denominator, or defense bars.
- Version is now 1.19.0 in the assembly, manifest, settings, and ModConfig.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors; 849,408 bytes; SHA-256 `e18691c8f790df8ad99db5cd8f1501c94f9f828b5fd09e840cab3107324cc8bc` for both builds.
- v0.115.0 OstySummonProbe: `RESULT PASS pass=28 fail=0`; real summons `6+32+2=40`, absorption `OSTY=5` with no child absorption, multi-source `A=1 B=2`, potion `BONE_BREW=4`, DTO/aggregator round-trip PASS, old JSON parent `5` / child `0`, mixed parent remainder `5` + child `5` = `10`, old chart has no Summon header.
- v0.115.0 SummonChartProbe: 480/660/760 widths, 11 rows, `bad=0`; Summon header and `32/6/2` percentages PASS.
- v0.115.0 HelpProbe: `RESULT PASS rows=15 metrics=4`.
- Static language gate: 12 localization files, both new keys present, help-panel wiring PASS.
- Full AutoSlayer standard seed 71401: victory, Defect, 3/3 acts, floor 49, 28 combat files, 57 summary sources, exit code 0.
- v0.111.1 runtime was not executed; only its Release build was verified. User visual acceptance remains pending.

## [1.18.0] - 2026-12-14

### Added
- Third-party Mod power hook overrides now receive the existing power-source context automatically at combat setup. The scan covers only PowerModel types whose assembly is not the game assembly; official powers keep their explicit registry.
- `OstyCmd.Summon` now resolves a `PowerModel` source through the recorded power-source map, handles `PotionModel` sources, and splits a summon across multiple recorded sources. A missing map falls back to the power ID instead of `unknown`.

### Changed
- `RushdownPower` (猛虎下山) draws now credit `WATCHER_RUSHDOWN.CardsDrawn`; the probe measured `0→1` while `UNTRACKED` stayed `0`.
- `SummonNextTurnPower` (唤起) summon absorption now credits `INVOKE.PetAbsorbed`; the probe measured `0→5` with `unknown=0`.
- Version is now 1.18.0 in the assembly, manifest, settings, and ModConfig.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors; 842,752 bytes; SHA-256 `5e43a6a4fb80553df2ea952c0685554c7c2f82b31cac97956fa7907232e3d61a` for both builds.
- v0.115.0 PowerDrawProbe: `RESULT PASS pass=15 fail=0`; automatic scan installed 403 third-party hooks, skipped 1 existing prefix, failed 0 across 464 types.
- `RushdownPower` hook prefix present; `WATCHER_RUSHDOWN.CardsDrawn 0→1`; `UNTRACKED 0→0`.
- Manual `SUMMON_NEXT_TURN_POWER` source: `INVOKE.PetAbsorbed 0→5`; `unknown=0`. Real `INVOKE` card play then turn-start summon: `INVOKE=5→7`, expected `+2`, `unknown=0`. Potion source `AMBERGRIS` recorded 2; multi-source `PROBE_A=1`, `PROBE_B=2`.
- Full AutoSlayer standard seed 71401: victory, Defect, 3/3 acts, floor 49, 27 combat files, 55 summary sources, exit code 0.

## [1.17.1] - 2026-12-14

### Fixed
- `NameLookup.Card` now resolves game card titles that do not use `<ID>.title`. It falls back to `<ID>.title.dingy`, `<ID>.title.fine`, and `<ID>.title.pristine` before returning the raw ID.
- The contribution panel now shows `黯淡匕首` instead of `DINGY_DAGGER` for the base Dingy Dagger. All three upgrade tiers share the same source ID, so the aggregated row uses the base-tier title; the probe does not claim per-tier row separation.
- Event, colorless, and Ancient-rarity cards were checked card by card. The only official card with non-standard title keys is Dingy Dagger.

### Changed
- Version is now 1.17.1 in the assembly, manifest, settings, and ModConfig.
- README version and compatibility notes record the localized source-name fix.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors; both DLLs are 840,192 bytes and share SHA-256 `cd74aae340cbe28cf1e84a81941b12f14d2f729c6a1d2e1457c64824cd2d1198`.
- v0.115.0 CardNameProbe: `all checked=718 fail=0`; `event checked=32 fail=0`; `colorless checked=138 fail=0`; `ancient checked=21 fail=0`; `PASS DINGY_DAGGER name=[黯淡匕首]`; `PASS chart label expected=[黯淡匕首]`; `RESULT PASS`.
- Static v0.115.0 card table: 746 card IDs have a resolvable title; only `DINGY_DAGGER` needs the tier fallback; EventCardPool 32 and Ancient-rarity 21 all have titles.
- v0.111.1 has no Dingy Dagger content; this round verifies its Release build only. User visual confirmation of the actual contribution window is still pending.

## [1.17.0] - 2026-12-13

### Added
- The contribution panel now records actual player Max HP gains and losses per source. `MaxHpGained` and `MaxHpLost` are separate from current-HP healing and current-HP loss.
- Max HP gain is captured on `CreatureCmd.GainMaxHp`; the actual heal remains in `HpHealed` and the same amount is also recorded in `MaxHpGained`. The help text explains that these are two metrics, not duplicate counting.
- Max HP loss is captured on the version-stable `CreatureCmd.SetMaxHp` exit. Only actual negative deltas for the local player are recorded; initial max HP and positive `GainMaxHp` deltas are ignored.
- Source context for loss-side relics (`LeafyPoultice`, `SereTalon`), `PaperCutsPower`, `NightTerrors`, and `Terminal` was added so those changes are attributed to the correct source instead of `UNTRACKED` or the room.
- The run summary chart adds a Max HP section with `+N`, `-N`, or `+N / -M`; it has no percentage and is hidden when there is no change. The help panel adds `contrib.help_max_hp`.
- All 13 interface languages add `chart.max_hp`, `contrib.help_max_hp`, and updated healing help. `NameLookup` gains power and modifier names for max-HP source rows.

### Changed
- `ContributionAccum`, `RunContributionAggregator`, `CombatTracker`, `ContributionPersistence`, the live snapshot, and the chart all carry the two new fields.
- Old JSON without the new fields loads as 0 and is not rewritten.
- Version is now 1.17.0 in the assembly, manifest, settings, and ModConfig.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 840,192 bytes and share SHA-256 `643dbd93eadf24a3198881105b51988f4b9f22863178901fca0dcf57117587ea`.
- v0.115.0 targeted probe: `RESULT PASS=15 FAIL=0`; gain `HpHealed=5`, `MaxHpGained=5`; loss without current-HP overflow `MaxHpLost=5`; loss with overflow `MaxHpLost=8` total; chart labels `+5`, `-8`, `+2 / -1`; old contribution JSON loaded 39 sources with new fields defaulting to 0.
- Persisted `combat_2_1.json`: `PEAR` has `HpHealed=5` and `MaxHpGained=5`; `SERE_TALON` has `MaxHpLost=8`.
- Help probe: `RESULT PASS rows=15 metrics=3`.
- All-language probe: `checks=119 RESULT PASS`; 358 keys per language table.
- Final v0.115.0 load: `v1.17.0 initializing`, `initialized successfully`, no mod-side `InitProfileId` warning; MaxHpGain/MaxHpLoss/PaperCuts/NightTerrors/Terminal patch bindings present.
- v0.111.1 runtime: full AutoSlayer seed 71501 (Defect, A10, 49 floors, 29 combat files, 52 sources); Max HP gain `10` matched the run save `10`; loss `0/0`. Targeted probe `PASS=15 FAIL=0`; help probe `rows=15 metrics=3`; clean load reached `profile ready` with no mod-side `InitProfileId` warning. The run history has 30 combat rooms; floor 38 event `BATTLEWORN_DUMMY_EVENT_V2_ENCOUNTER` is still not written, matching the known event-combat gap.
- Review follow-up: out-of-combat healing/Max HP changes now mark the live snapshot dirty; help text explains green/red bars and the current-HP rule; the defense bar renders `UpgradeBlock`; release gate covers FileVersion, settings, min game version, and RitsuLib dependency (21/21 PASS).

## [1.16.0] - 2026-12-13

### Changed
- Added support for Slay the Spire 2 v0.115.0. The active compatibility baseline is now v0.111.1 and v0.115.0; v0.113.1 and v0.114.0 are historical.
- Upgraded the RitsuLib compile dependency and manifest minimum to `0.6.21`.
- Startup now waits for `SaveManager.IsProfileInitialized` before loading the full run-history snapshot. The old path triggered `InitProfileId must be called on SaveManager!` during mod initialization.
- The contribution panel `?` help legend now covers every bar colour: card, relic, potion, pet, modifier, attributed damage, buff mitigation, debuff mitigation, enemy strength reduction, self damage, pet waste, upgrade bonus, stars, healing, and generated/transformed sub-bars.
- Added help definitions for upgrade damage/block and generated/transformed sub-bars in all 13 interface languages.
- Legend colours now come directly from `ContributionChart.HelpLegend`; the help panel no longer duplicates colour constants.

### Verification
- v0.111.1 and v0.115.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 820,224 bytes and share SHA-256 `4982ac6504970047a5f4df7dd10f5c0cf89c41e67d1df195d824b775df2c3846`.
- v0.115.0 load: `v1.16.0 initializing`, settings page registered, 34 Fool hooks installed, 89 patches applied; no `InitProfileId` warning from this mod; profile-ready history load returned 236 files.
- v0.115.0 full AutoSlayer seed 71401: victory, Defect, 3/3 acts, floor 49, 28 combat files, 57 summary sources. Save comparison: 28/28 combat floors, 43/43 combat healing, 260/260 shop gold.
- Help probe on v0.115.0: `RESULT PASS rows=15 metrics=2`.
- Static legend gate: `PASS legend_rows=15 bar_colors=14 languages=13`.
- v0.111.1 runtime launch: not verified; only the Release build was verified in this round.

## [1.15.6] - 2026-12-01

### Changed
- The run-history "Run Stats" entry button is now `210×58`, down from `224×64`. Its inner content margin is reduced from `4` to `2`. Font size stays 33, position stays `(30, 210)`, and the label is unchanged.
- Version updated to 1.15.6 in the assembly, manifest, and settings.

### Verification
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 808,448 bytes and share SHA-256 `a98eae98097f3af68b9eeb4973c2e8c1789edee734cb276bef306601513920be`.
- v0.114.0 button probe: `pos=(30, 210)`, `size=(210, 58)`, `font=33`, margins `2,2,2,2`; text `195×46` fits inside `206×54`; popup and right window opened; `RESULT PASS`.
- Release gate: 16/16 PASS; version check: `version-ok 1.15.6`.
- Clean headless load after probe removal: `v1.15.6 initializing`, `initialized successfully`; no probe loaded.

## [1.15.5] - 2026-12-01

### Changed
- The run-history "Run Stats" entry button is now `224×64`, down from `280×67.5`. Font size stays 33, position stays `(30, 210)`, and the label is unchanged.
- Version updated to 1.15.5 in the assembly, manifest, and settings.

### Verification
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 807,936 bytes and share SHA-256 `a2e284a65549e184be065745ee02066e1c47135a9bdf318a30969f9e05f5070b`.
- v0.114.0 button probe: `pos=(30, 210)`, `size=(224, 64)`, `font=33`; text `195×46` fits inside `216×56`; popup and right window opened; `RESULT PASS`.
- Release gate: 16/16 PASS; version check: `version-ok 1.15.5`.
- Clean headless load after probe removal: `v1.15.5 initializing`, `initialized successfully`; 70-second timeout exit 124; no probe loaded.

## [1.15.4] - 2026-12-01

### Changed
- The run-history "Run Stats" entry button is now `280×67.5`, down from `350×75`. Font size stays 33, position stays `(30, 210)`, and the label is unchanged.
- Version updated to 1.15.4 in the assembly, manifest, and settings.

### Verification
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 807,936 bytes and share SHA-256 `5f62d7ef7314b051715094772562f76cadc567a5056fb38dd763b56a6ea205e7`.
- v0.114.0 button probe: `pos=(30, 210)`, `size=(280, 67.5)`, `font=33`; text `195×46` fits inside `272×59.5`; popup and right window opened; `RESULT PASS`.
- Local install: `v1.15.4 initializing`; probe mod removed after the run.
- Clean headless load after probe removal: `v1.15.4 initializing`, `initialized successfully`; 75-second timeout exit 124; no probe loaded.

## [1.15.3] - 2026-11-30

### Changed
- The Mod info author is now two lines: `steam@再玩小卡组找人弄你` and `github@Rim-World`.
- Added a 1024×1024 square cover for the Mod info page. The cover ships in `sts2_statsthespire_local.pck`; `has_pck` is now `true`.
- Version updated to 1.15.3 in the assembly, manifest, and settings.

### Verification
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 807,936 bytes and share SHA-256 `eea380f8c71daae845fc9f27ac111d6fab0ba71aadc068b7bd80fb4857f06722`.
- PCK: 704,440 bytes, SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`; Godot 4.5.1 load test: `RESOURCE_EXISTS=true`, `TEXTURE_SIZE=1024×1024`.
- Manifest parses; author contains a newline; `version=1.15.3`, `has_pck=true`.
- Headless game load: `Loading Godot PCK ...\sts2_statsthespire_local.pck`; `v1.15.3 initializing`; `initialized successfully`; 75-second timeout exit 124.
- Release gate: `passes=16 failures=0`; PCK magic and `mod_image.png` entry checked.

## [1.15.2] - 2026-11-30

### Changed
- The contribution panel auto-open toggle is off by default for new profiles. The existing user `mod_prefs.json` is never overwritten by a normal update.
- The local `mod_prefs.json` was reset to all code defaults only because the user explicitly requested it: contribution panel off; relic stats and intent state machine on; all other values unchanged from defaults.

### Verification
- Source check: `FeatureToggles.ContributionPanel` default `false`; `LoadOverrides` does not call `SaveSettings`; manifest and settings version `1.15.2`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 807,936 bytes and share SHA-256 `434b3fd83d556827758737398dbba83ff25abbb73c7ea9ac18c097b7d8496d39`.
- Installed 1.15.2 over 1.15.1 without touching `mod_prefs.json`; the preferences hash stayed unchanged through install and a headless load.
- Headless load: `v1.15.2 initializing`; 827 bound entries and 459 distinct targets; `Ctrl+F8` registered; 75-second forced end, exit 124.
- Local reset checked: 12 preference fields exactly equal code defaults.
- Release gate: `passes=12 failures=0`; `version-ok 1.15.2`.

## [1.15.1] - 2026-11-29

### Changed
- The RitsuLib settings description no longer lists the language count or language names. It keeps the feature summary and the game-language follow and restart notes.
- The contribution panel auto-open toggle remains default-on for new profiles. The current user's `mod_prefs.json` is migrated to `true` at install time; other fields are unchanged.

### Verification
- 13 `settings.page_description` entries checked: no `12`, no semicolon language list, expected language-specific tail present.
- `FeatureToggles.ContributionPanel` default checked as `true`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 807,936 bytes and share SHA-256 `0a544a5130fba8282d2e65b95944dc731484aa35df73117cec941974e951fe9e`.
- Installed build loads as `v1.15.1 initializing`; 827 bound entries and 459 distinct targets; `Ctrl+F8` registered. The process was forced to end after 75 seconds, exit 124.
- Release gate: `passes=12 failures=0`; `version-ok 1.15.1`.

## [1.15.0] - 2026-11-29

### Added
- 11 new interface dictionaries: Japanese (`jpn`), Korean (`kor`), German (`deu`), French (`fra`), Italian (`ita`), Castilian Spanish (`spa`), Latin American Spanish (`esp`), Brazilian Portuguese (`ptb`), Russian (`rus`), Polish (`pol`), and Indonesian (`ind`).
- The interface follows the game language. Turkish, Thai, and Arabic fall back to English. Simplified and Traditional Chinese continue to share the existing Chinese text.
- Character, relic, card, power, act, mode, room, rarity, and pet names use the game v0.114.0 official localisation values.
- Language-aware list separators, duration, win/loss values, state-machine condition labels, and melody short names.

### Changed
- `Localization.cs` is now the core of a `partial` localisation class. Each new language has its own `Localization.<Code>.cs` file.
- The RitsuLib settings description now lists the supported languages and the restart requirement.
- README, SDD, SPEC, PRD, and the plan index describe the expanded language support.

### Verification
- All 11 new dictionaries: 348 keys each; no missing or extra keys; placeholders and `\n` newlines match English.
- `AllLanguagesProbe`: 119 checks PASS across `eng`, `zhs`, `zht`, 11 new languages, `tur`, `tha`, and `ara`; official proper-name checks, fallback checks, and real odds-panel UI checks pass.
- 11 screenshots at 2560×1440: `all-lang-jpn.png` through `all-lang-ind.png`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings.
- User in-game visual check is not confirmed.

## [1.14.4] - 2026-11-29

### Changed
- English potion hover title is now `Potion Drop Chance (Next Combat)`.
- English pity note uses explicit potion drops and `percentage points`; it no longer uses `10 points`, `a potion roll`, or `a miss`.
- English card extra-group note uses `not counted in this group`; it no longer uses `are excluded`.

### Verification
- `OddsSummaryProbe` 1.14.4 PASS: Chinese text unchanged; English title, note, and card note exact; old English phrases absent; card `0.5% / 18.3%`; potion `0% / 2.5%`; forced `100% / 100%`; both indicators 202×56 with 20 px text; label widths 121 and 93; HBox check `cardX=30, potionX=238`.
- 2560×1440 screenshots: `odds-topbar-layout.png`, `odds-card-panel.png`, `odds-potion-panel.png`; windowed probe exit 0.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; DLL 577,536 bytes; SHA-256 `9198bf7475c5ae1e2d448255e3e028ff6b826f2e8c1ace111b23fc7858789aec`; both hashes equal.
- User in-game visual check is not confirmed.

## [1.14.3] - 2026-11-29

### Changed
- The potion hover title is now `下一场战斗药水掉落概率`.
- The potion pity note uses `掉落药水后` and `未掉落则 +10 个百分点`; it no longer uses `掉出`.
- The card extra-group note uses `未记入本组`; it no longer uses `不计入本组`.

### Verification
- `OddsSummaryProbe` 1.14.3 PASS: exact potion title and note; card note uses `未记入本组`; old words are absent; card `0.5% / 18.3%`; potion `0% / 2.5%`; forced `100% / 100%`; both indicators 202×56 with 20 px text; label widths 121 and 93; HBox check `cardX=30, potionX=238`.
- 2560×1440 screenshots: `odds-topbar-layout.png`, `odds-card-panel.png`, `odds-potion-panel.png`; windowed probe exit 0.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; DLL 577,536 bytes; SHA-256 `4c6ef4d53227b5d24f6b1b06b1ebae12dfabaa9cb3a1f59ceaf368625d3adcb8`; both hashes equal.
- User in-game visual check is not confirmed.

## [1.14.2] - 2026-11-29

### Changed
- The top-bar indicators now use a 144-unit text column and a 202-unit row. The two indicators are 6 units apart; the group has a 24-unit leading spacer and a 12-unit spacer before the map button.
- The smaller fixed width moves the indicator group right and removes the large blank area measured in 1.14.1.
- The potion hover panel now explains the game's pity rule: base 40%; a potion roll lowers the next chance by 10 points; a miss raises it by 10; elite rooms add 12.5 points; ascension does not change potion odds; there is no reset.

### Verification
- `OddsSummaryProbe` 1.14.2 PASS: card `0.5% / 18.3%`; potion `0% / 2.5%`; forced `100% / 100%`; both indicators 202×56 with 20 px text; label widths 121 and 93; maximum tested width 133; HBox check `cardX=30, potionX=238`.
- 2560×1440 screenshots: `odds-topbar-layout.png`, `odds-card-panel.png`, `odds-potion-panel.png`; windowed probe exit 0.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; DLL 577,536 bytes; SHA-256 `0402ef55f480e9272e78cb75f821438c98d858f26506d0fc0e7247f66fc97434`; both hashes equal.
- User in-game visual check is not confirmed.

### Notes
- Source check of `PotionRewardOdds`: base `0.4`, win `-0.1`, miss `+0.1`, elite `+0.125`; no reset branch. The 40% start and 30% after a potion are correct.

## [1.14.1] - 2026-11-29

### Fixed
- The card and potion top-bar indicators no longer overlap their icons or neighboring controls. Each indicator root now reserves 248 layout units; the text reserves 190 units and uses 20 px.
- The top-bar text no longer shows `普通`, `精英`, or `Boss`. Each item shows only `normal% / elite%`.

### Changed
- `CardDropOddsIndicator` and `PotionOddsIndicator` use one `Label` instead of two stacked labels.
- `FormatCompactPercent` removes `.0` from whole percentages: `0%`, `100%`.
- Removed the unused top-bar `odds.regular_short`, `odds.elite_short`, and `carddrop.boss_short` localization keys.

### Verification
- `OddsSummaryProbe` 1.14.1 PASS: card `0.5% / 18.3%`; potion `0% / 2.5%`; forced `100% / 100%`; both indicators 248×56 with 20 px text; HBox gap check passed.
- 2560×1440 screenshots: `odds-topbar-layout.png`, `odds-card-panel.png`, `odds-potion-panel.png`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; DLL 576,512 bytes; SHA-256 `176739baa3c11af84f57a19b8f4658ba8a25dcd2c9b47934ea0dd9f7fd9c6864`; both hashes equal.
- Installed to `mods/sts2_statsthespire_local`; `v1.14.1 initializing`, settings page and `Ctrl+F8` registered; test probe removed.
- User in-game visual check is not confirmed.

## [1.14.0] - 2026-11-29

### Added
- The card-drop indicator now uses the native rare (gold) card reward icon and shows two labels: normal-combat and elite-combat chance to see at least one rare card.
- The potion indicator now shows normal-combat and elite-combat drop odds next to the icon. The elite value uses the game's `+12.5%` bonus; forced potion rewards show `100.0%` for both rows.
- The card hover panel now has a compact layout: name column 92, value columns 68, column gap 8, and content separation 1. The extra-group note wraps instead of widening the panel.

### Changed
- `InfoModPanel.Create` accepts an optional content separation. `AddWrappedLabel` provides wrapped note text.
- `CombatUiOverlayPatch.TryAttachDeferred` shows the indicators before refreshing their labels, so the first visible frame no longer shows `—`.

### Verification
- `OddsSummaryProbe` PASS: icon path `reward_icon_rare`; card summary `普通 0.5%` / `精英 18.3%`; potion `普通 0.0%` / `精英 2.5%`; forced `100.0%` / `100.0%`; panel separation 1; note wraps; panel 268×203.
- 2560×1440 rendered screenshots: `odds-card-panel.png` and `odds-potion-panel.png`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; DLL 576,512 bytes; SHA-256 `9db641825a2611c7286091eb5bf1314e0157923cea1737cf8b664c665186b51b`; both hashes equal.
- Installed to `mods/sts2_statsthespire_local`; `v1.14.0 initializing`, settings page and `Ctrl+F8` registered; installed DLL hash matches the output package; test probe removed.
- No probability formula changed. Card odds still read `CardRarityOdds` (including A7+ Scarcity); potion odds still read `PotionRewardOdds.CurrentValue` with the elite bonus. The game has no potion ascension drop-rate branch.
- User in-game visual check is not confirmed.

## [1.13.3] - 2026-11-29

### Fixed
- `ClarityPower.ModifyHandDraw` now records each turn's +1 hand draw to the `CLARITY` potion source. Before this fix, the immediate potion draw was recorded but the following two turns' bonus draws were missing.

### Added
- Test-only `CombatOracleProbe` for v0.111.1 and the matching comparison script. The probe records `CombatHistory`, damage-given events, block-gain attribution context, invincible-target state, and `AutoPlayedCount`.
- The comparison separates consumed block (`EffectiveBlock + ModifierBlock`) from `UpgradeBlock`, checks per-floor play and draw totals, and reports `UNTRACKED` block against contextless block gains. A no-source event combat is `SKIP_EMPTY`, not a missing ordinary combat.

### Verification
- v0.111.1 seed 1 full AutoSlay: 3 acts, 49 map points, 32 oracle records, 31 mod combat files; 31 PASS, 1 SKIP_EMPTY, 0 DIFF.
- Totals match exactly: damage 5057, consumed block 679, plays 594, draws 212.
- Floor 39 draw count changed from 8/10 on 1.13.2 to 10/10 on 1.13.3. `CLARITY` records 3 draws (one immediate, two later hand draws).
- Floor 38 `BATTLEWORN_DUMMY_EVENT_V1_ENCOUNTER` has no source and no mod file; the oracle keeps 5 entries with `reason=next_combat`.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs share SHA-256 `af819e13959cc5bf4b5daabb25cdf4ee74db5d4fd620e9198bc73dca77f2b3d1`.
- Test probes and the AutoSlay gate were removed from the game; only the 1.13.3 main mod remains installed.

## [1.13.2] - 2026-11-29

### Fixed
- Contribution chart rows now share fixed indent, name, play-count, and value columns. Cards, relics, potions, sub-entries, and cost rows start and end their bars at the same X position.
- The bar track expands to the remaining panel width and repaints after resize, instead of using one fixed 380 px width for every source type.
- The value/percentage column is fixed-width and right-aligned, so rows with different numbers no longer shift the right edge.
- Sub-entry and cost rows now use the same 18 px indent column as ordinary rows; auto-play cards no longer get a wider play-count column than relics and potions.

### Verification
- `ChartAlignProbe` builds a card/relic/potion dataset with manual and auto plays, a sub-entry, and a self-damage cost row. At widths 480, 660, and 760 it reports 29 rows with identical bar left/width/right and value left/width/right; `RESULT PASS fail=0`.
- v0.111.1: main mod `v1.13.2 initializing`, settings page registered, `Ctrl+F8` registered, 755 bound entries/422 distinct targets; clean install load completed.
- v0.111.1 and v0.114.0 Release builds: 0 errors, 7 existing nullable warnings; both DLLs share SHA-256 `7289a7a1e70434583b5d4dfc4830ce3e8ab112132e4cbb4b5327eb417104d86e`.
- v0.114.0 and manual UI visual checks remain unverified.

## [1.13.1] - 2026-11-28

### Changed
- Remove the duplicate `LostLutePower.AfterCardPlayed` context registration from `PowerHookContextPatcher`. `FoolContentPatch` is now the sole production owner and continues to resolve the type by name for older game versions.
- Extend `AutoSourceProbe` with exact `AutoPlayedCount`/`TimesPlayed` assertions, real-source priority, manual `THE_FOOL` and `CASCADE` plays, LostLute/Distilled Chaos damage checks, a production patch-count check, and live JSON save/reload.
- Correct the plan, README, source checklist, SPEC traceability, and test registry to match the verified scope.

### Verification
- v0.114.0 `AutoSourceProbe` 11/11 PASS: one LostLute production prefix/postfix; Hellraiser auto=1/damage 6; LostLute auto=1/damage 32; real relic source auto=1/damage 32; manual The Fool auto=2/times=1; manual Cascade auto=2/times=1; HowlFromBeyond auto=1; Distilled Chaos auto=3/damage 18; Imbued auto=1/damage 6; HistoryCourse auto=1/damage 32; live JSON and reload auto=2/times=1.
- v0.113.1 main mod initialized as `v1.13.1`; `LostLutePower` was absent and logged as skipped. The test environment's RitsuLib failed to initialize, so the directed probe did not run.
- Release builds against v0.111.1, v0.113.1, and v0.114.0: 0 errors, 7 existing nullable warnings; all three DLLs share SHA-256 `9b5fb559fa20a71955048985010f5d3c4bc7f8330869f7a5fb12892c211a3d6c`.

## [1.13.0] - 2026-11-28

### Changed
- Add relic context for `HistoryCourse.AfterAutoPrePlayPhaseEntered`; the copied attack now credits `HISTORY_COURSE` instead of the copied card.
- Add power context for `HellraiserPower.AfterCardDrawnEarly`, `ImitationLearningPower.AfterCardPlayed`, and `LostLutePower.AfterCardPlayed`. `LostLutePower` is resolved by runtime type name and skipped on v0.111.1.
- Add fallback mappings `HELLRAISER_POWER` → `HELLRAISER`, `IMITATION_LEARNING_POWER` → `IMITATION_LEARNING`, and `LOST_LUTE_POWER` → `LOST_LUTE`. Real power sources keep priority.
- Keep existing auto-play paths unchanged: card `OnPlay`, Bombardment/HowlFromBeyond self-play, Imbued enchanted-card, Distilled Chaos potion, and Sly (explicitly unsplit).

### Verification
- v0.114.0 `AutoSourceProbe` 7/7 PASS: HistoryCourse `auto=1`, 32 damage; Hellraiser `auto=1`, 6 damage; LostLute `auto=1`; Distilled Chaos `auto=3`; Imbued card root; HowlFromBeyond `auto=1`, 18 damage; The Fool `auto=2`.
- All source rows keep `TimesPlayed=0`; no auto-card child rows.
- Release builds against v0.111.1, v0.113.1, and v0.114.0: 0 errors, 7 existing nullable warnings; all three DLLs share SHA-256 `610ccba21a0b5590963edb94a4697ca5e0b614e8b11cfa23817e4073623aacc7`.
- v0.114.0 final load: `v1.13.0 initializing`; `PatchInventory` 828 bound entries and 458 distinct targets.
- v0.113.1/v0.111.1 runtime and ImitationLearning's multiplayer-only trigger remain unverified.

## [1.12.0] - 2026-11-28

### Changed
- Whispering Earring (`WHISPERING_EARRING`) now sets its relic context for `AfterAutoPrePlayPhaseEnteredLate`. Every card auto-played by Vakuu's first turn resolves to the relic root instead of its own card row.
- Auto-played card damage, modifier damage, upgrade damage, block, block modifiers, mitigation, self-damage, pet values, draw, energy, stars, and healing go to the relic row. `AutoPlayedCount` increments per actual auto play; `TimesPlayed` stays manual-only.
- The relic's +1 energy per turn keeps its existing `ModifyMaxEnergy` attribution and is not counted in the auto-play row.

### Verification
- v0.114.0 `EarringProbe` PASS: `auto=2`, direct damage 32, effective block 5 after the enemy attack, `TimesPlayed=0`, `EnergyGained=1`, and no BLUDGEON/DEFEND_SILENT auto rows.
- Release builds against v0.111.1, v0.113.1, and v0.114.0: 0 errors, 7 existing nullable warnings; all three DLLs share SHA-256 `f4129eb1990ac0f14fd91d1d27c648cf81a2287093a77d37dcb82b38cc8ab7c2`.

## [1.11.0] - 2026-11-28

### Changed
- Auto-played cards roll up to their root source. Mayhem, Stampede, and Simpleton auto-play damage, modifier damage, upgrade damage, block, draw, energy, stars, healing, self-damage, and pet values are written to the source card row.
- `TimesPlayed` counts manual source plays only. Add `AutoPlayedCount` for auto plays and show both counts in the contribution chart.
- Auto-played cards no longer create their own contribution row. Nested auto-plays inherit the root; a manual card nested in an auto chain stays on its own row.
- Add the missing Stampede `AfterAutoPostPlayPhaseEntered` context. Map the real `SIMPLETON_POWER` (and legacy `SIMPLEON_POWER`) to the `SIMPLEON` card source.
- Persist `AutoPlayedCount` in combat, run-summary, and live JSON. Old JSON reads the missing field as 0.
- Version and manifest move to 1.11.0.

### Verification
- v0.114.0 targeted probe: `RESULT PASS pass=5 fail=0` with the final 1.11.0 DLL. Mayhem, Stampede, and Simpleton root rows have the expected auto count; actual damage matches the root damage; auto-card rows and power rows are absent; nested auto and manual-in-auto stack tests pass.
- Live JSON contains `AutoPlayedCount` on source rows. Old-field default is covered by the persistence path; the field was not round-tripped through an old save file.
- v0.114.0 final load: one `v1.11.0 initializing`; `PatchInventory` 818 bound entries and 454 distinct targets; `Ctrl+F8` registered; no test probe in `mods`.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; all three DLLs share SHA-256 `c5d6de8337bb452eb8b4351806d695266f40eff4ed25b5f15f73a39268807c0a`.
- v0.113.1 runtime probe: failed in the test copy because RitsuLib 0.6.15 could not satisfy the 0.6.16 runtime request; the test was not accepted as code evidence. v0.111.1 runtime: not run because no local runtime is installed.
- Contribution chart visual check: not done.

## [1.10.0] - 2026-11-27

### Changed
- Add Slay the Spire 2 v0.114.0 support while keeping v0.111.1 and v0.113.1.
- Upgrade the compile dependency to `STS2.RitsuLib.Compat.0.111.0` 0.6.16; the manifest now requires RitsuLib 0.6.16.
- `HappyFlower` and `FakeHappyFlower` now patch `AfterPlayerTurnStartEarly` on v0.114.0 and keep `AfterSideTurnStart` on v0.113.1.
- `TunePower` selects `AfterSideTurnEnd` on v0.113.1 and `AfterCardPlayed` on v0.114.0 at runtime.
- Remove the `v0.113` label from the modern `CreatureCmd.Damage` root guard; the same `DamageTargetData` overload works on v0.114.0.

### Verification
- Release builds against v0.111.1, v0.113.1, and v0.114.0: 0 errors, 7 existing nullable warnings.
- v0.114.0 + RitsuLib 0.6.16 isolated load: one `v1.10.0 initializing`; settings page registered; `PatchInventory` 816 bound entries and 453 distinct targets; `FoolContent` 34/34 hooks.
- v0.114.0 standard AutoSlayer seed 71401: victory, Silent, standard, 3/3 acts, floor 49, 28 combats, 71 summary sources, exit code 0. First run exited with code 1 at floor 8; a retry reached Act 2 Boss, and the full run completed.

## [1.9.6] - 2026-11-25

### Fixed
- Correct the Lasting Candy 3/4-card parity. `RewardsCmd.GenerateForRoomEnd` populates card rewards before `CombatRoom.OfferRoomEndRewards` calls `BeforeCombatRewardOffered`, so `CombatRewardsSeen` has not been incremented yet. The current count must be odd for the fourth card; 1.9.5 used the opposite parity.
- Update the pure calculator fixture to assert count 0 → no fourth card, count 1 → fourth card, count 2 → no fourth card.

### Verification
- Pure calculator probe: 16/16 PASS.
- v0.113.1 UI probe and isolated main-mod load: PASS.
- v0.113.1 and v0.111.1 Release builds: 0 errors.
- Real Lasting Candy UI, v0.111.1 runtime, and graphical visual check: not done.

## [1.9.5] - 2026-11-25

### Changed
- The top-bar card drop panel now shows the next base card reward group's rare-count distribution: 0..N rare cards and at least 1 rare. The old single-card primary metric is removed.
- The group uses the game's sequential pity rule: raw rare resets the offset to `-0.05`; raw non-rare adds `RarityGrowth` up to `0.4`; mapped rarities do not change the offset update.
- Lasting Candy adds a fourth power card on its triggering combat. The fourth card uses the base rarity table, does not read or advance the shared offset, and is included in the group distribution.
- Boss rewards are all rare. Big Game Hunter mutates the shared elite creation options to rare-only; the Lasting Candy fourth card therefore remains rare, and adding it requires a rare power card in the pool.
- The panel keeps the Regular/Elite columns, labels the group size, and notes that Prayer Wheel, White Star, and The Hunt extra reward groups are excluded. White Star still resets later odds.
- Missing card-pool rarities are remapped in the game order. The panel shows "Probability unavailable" instead of an invalid value when calculation fails.

### Verification
- Pure calculator probe: 16/16 PASS, including A0/A7+, regular/elite, 3/4 cards, Boss, Big Game Hunter, missing rarity, offset reset, and invalid inputs.
- v0.113.1 real hover-panel probe: title, 3-card subtitle, 0..3 rows, at-least-one row, extra-group note, and offset refresh PASS.
- v0.113.1 isolated main-mod load: one `v1.9.5 initializing`; settings page and `Ctrl+F8` registered.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 565,248 bytes with SHA-256 `08a22766be47f8a614510b5be2e5a8a75fbd637084ee17ba1763753793e023e0`.
- v0.111.1 runtime and graphical visual check: not done.

## [1.9.4] - 2026-11-25

### Fixed
- Convert `SaveManager.GetProfileScopedPath` results from Godot `user://` paths to OS paths before using `System.IO`. 1.9.3 passed virtual paths to `File.Exists`, so real current-save protection never matched.
- Read `current_run.save` / `current_run_mp.save` from all three game profiles, not only the active profile. Contribution data is account-wide.
- Only prune directories whose names parse as `{StartTime}_{seed}`; unknown backup or user directories under `contributions/` are preserved.
- Pre-scan a run tree for nested junctions or symlinks and skip the whole tree; a nested reparse point could otherwise cause partial deletion or an exception. The contributions root itself is also rejected if it is a reparse point.
- Require every saves path to resolve to an absolute OS path; unresolved or virtual paths force cleanup to skip.

### Verification
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 553,472 bytes with SHA-256 `9387ef9c177d1c6d25510551a794a683638d95745d4d1e75094b93b030a4fa92`.
- Real-profile probe: `user://...` resolves to an existing OS saves directory; all three profile paths resolve; a real `current_run.save` created only when absent yields `HasCurrentSave=true` and protects an old temp run directory; the file is removed in `finally`.
- Temporary-directory probe: expired run directory and legacy file removed; protected run/legacy and unknown directory kept; disabled mode removes nothing; multi-directory merge passes; `RESULT PASS`.
- v0.113.1 runtime: not run. Graphical visual check: not done.

## [1.9.3] - 2026-11-25

### Changed
- Restore the default 90-day contribution cleanup removed in 1.5.2.
- Add a RitsuLib **Auto-clean** toggle, stored as `auto_cleanup` in `mod_prefs.json`; default is on.
- Protect runs referenced by `current_run.save` and `current_run_mp.save`; skip cleanup if the current save cannot be parsed.
- Skip reparse points and isolate per-file/per-directory failures.

### Verification
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings.
- v0.111.1 retention probe: old directory and legacy file removed; protected directory/file kept; disabled mode removed nothing; `start_time`/seed parsed; RitsuLib toggle present and defaults to true.
- Startup cleanup log: first run removed 57 expired files and 0 directories; second run removed 0.
- Graphical visual check and v0.113.1 runtime: not done.

## [1.9.2] - 2026-11-25

### Changed
- The run-history "Run Stats" entry button is now `350×75`; height and font size 33 stay at 1.5x, while width is trimmed from 390 to reduce side padding.
- The top-left position remains `(30, 210)`. The popup geometry and chart content are unchanged.

### Verification
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 519,168 bytes with SHA-256 `6ed5214993ccf3ad0d0e68612cbb6e734cb77dc9dfe67965cd061b1490b1f3cf`.
- v0.111.1 headless button probe: `pos=(30, 210)`, `size=(350, 75)`, `font=33`; `RESULT PASS`; popup and right window both opened.
- Final v0.111.1 load: one `v1.9.2 initializing`; `Ctrl+F8` registered.
- Installed DLL hash matches `10.OUTPUT/1.9.2/`.
- Graphical visual check and v0.113.1 runtime: not done.

## [1.9.1] - 2026-11-25

### Changed
- The run-history "Run Stats" entry button is now `390×75` with font size 33, up from `260×50` and 22. Its top-left position remains `(30, 210)`.
- `RunHistoryPatch.CreateEntryButton` now owns the button metrics so the injection path and test probe use one definition.
- The button text and chart icon scale with the font; the side-by-side popup geometry is unchanged.

### Verification
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 519,168 bytes with SHA-256 `699d6a9108fc298c69747ad4090157e931d7058b86fa5d4941b9d83743c8df11`.
- v0.111.1 headless button probe: `pos=(30, 210)`, `size=(390, 75)`, `font=33`, text `📊  本局统计`; `RESULT PASS`; popup and right window both opened.
- Final v0.111.1 load: one `v1.9.1 initializing`; `Ctrl+F8` registered; no probe loaded.
- Installed DLL hash matches `10.OUTPUT/1.9.1/`.
- Graphical visual check and v0.113.1 runtime: not done.

## [1.9.0] - 2026-11-23

### Changed
- The mod UI language now follows the game language. `zhs` and `zht` use the simplified Chinese UI; all other languages use the English UI.
- Game term names always use the game's current official localization table. English name tables and English-first fallback logic were removed.
- The RitsuLib language setting was removed. `mod_prefs.json` `language` is ignored and is dropped on the next settings save.
- README and the settings page now state that the game must be restarted after a language change.

### Verification
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; DLL 518,656 bytes, SHA-256 `a6ffcd0b03db6f017be57341d75966c17cec17c48ea9ba8fb807fe4667fd06fb`.
- Language probe: `zhs` UI CN / `打击` / `瓦库`; `zht` UI CN / `打擊` / `瓦庫`; `eng` UI EN / `Strike` / `Vakuu`; `jpn` UI EN / `ストライク` / `ヴァクー`.
- `mod_prefs.json` still contained `language=CN` during `eng` and `jpn` runs; both displayed English, so the old value is ignored.
- Final v0.113.1 load: one `v1.9.0 initializing`; `Ctrl+F8` registered; no language probe string in the release DLL.
- Release gate: 12/12 PASS.
- Graphical UI inspection and v0.111.1 runtime: not done.

## [1.8.3] - 2026-11-23

### Changed
- The default contribution-panel hotkey is now `Ctrl+F8`, reducing collisions with other mods that use plain `F8`.
- Missing or invalid bindings fall back to `Ctrl+F8`. Existing `mod_prefs.json` values are not migrated automatically; only the local profile was changed on request.
- The settings hint, in-panel help, READMEs, and SPEC now describe `Ctrl+F8` as the default.

### Verification
- v0.113.1 load: PASS. `v1.8.3 initializing` appeared once; the mod registered `Ctrl+F8`; no `F8` registration for StatsTheSpire.
- v0.111.1 and v0.113.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 574,464 bytes with SHA-256 `25d96a33077dabc9bca32ae7953ebf5cc585099537f7f0edfe09b7112e517b93`.
- Local `mod_prefs.json`: `contribution_panel_hotkey` is `Ctrl+F8`; all other fields unchanged. Backup: `TMP/1.8.3/mod_prefs.before-1.8.3.json`.
- Release gate: 12/12 PASS; installed DLL hash matches `10.OUTPUT/1.8.3/`.
- User physical `Ctrl+F8`: not done.

## [1.8.2] - 2026-11-23

### Changed
- The contribution hotkey (F8 by default) is now ignored while the paired run-history windows are open. The replay windows stay visible, keep their geometry, and keep `sts_replay_window`.
- The live contribution panel still opens and closes with the same hotkey after the run-history windows are closed. The replay close button, Esc, and the dim layer still close both windows.

### Verification
- v0.113.1 in-game probe: PASS. Real 49-floor run `1795349355` opened both windows at left 680×900 and right 680×900. Calling the registered hotkey callback kept popup, left, right, `sts_replay_window`, size, and position unchanged. Right close then removed both windows. After close, the live panel opened and closed normally.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 574,464 bytes with SHA-256 `2c151dec7342b4065254e392e8f7b11499e138d89ee63a1deab4ffb245a969b9`.
- Installed v0.113.1 load: one `v1.8.2 initializing`; F8 registered. User physical F8 check: not done.

## [1.8.1] - 2026-11-23

### Changed
- Removed the left statistics window's close button. The right contribution window's close button now closes both windows. Esc and the dim layer still close both.
- Both run-history windows now use the same width and height. At 1920×1080 they are 680×900 each, separated by 16 px and centered with 272 px side margins.
- The right help and close buttons grew from 32×32 to 40×40 with 18 px text. They now use high-contrast fills, bright 2 px borders, white text, and a dark outline.
- The left window's title is 30 px; its outer side margins are 18 px; section inner padding is 16 px; table column gaps are 16 px; numeric columns are at least 64 px wide.
- `ContributionPanel.ShowRunReplay` now receives a close callback. The replay close button calls `RunHistoryPatch.CloseOpenPopup`; the live F8 panel still closes only itself.

### Verification
- v0.113.1 in-game layout probe: PASS. Use real 49-floor history `1795349355.run`. Left window `(272,90)` 680×900; right window `(968,90)` 680×900; gap 16; both side margins 272; width 71.7% and height 83.3%. Left has no close button; both right buttons are 40×40 with 2 px borders and 18 px text. Right close removed both windows. Left content height 799, no vertical scrolling.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs are 574,464 bytes with SHA-256 `12860ba0dd0b6c5931aa83ca2dac6945d1fdfe0476f68b9dc731fe3b161d554e`.
- Version check `version-ok 1.8.1`; release gate `passes=12 failures=0`; installed v0.113.1 load showed one `v1.8.1 initializing` and registered F8.
- User visual check not done.

## [1.8.0] - 2026-11-23

### Changed
- The run-history 「本局统计」 entry now opens two side-by-side windows: single-run statistics on the left and the contribution chart on the right.
- Removed the 「查看贡献图表」 button. The contribution window opens automatically with the statistics window.
- The left window no longer repeats the 「本局统计」 title. Section padding, row gaps, and font sizes are tighter, so a 49-floor run's sections fit without vertical scrolling at 1920×1080.
- The replay window is fixed in place. Drag and resize handlers ignore it, and closing it restores the live F8 panel's anchors, saved size, and saved position.
- Runs without a persisted contribution summary show the right window with the existing empty-state message.

### Verification
- v0.113.1 in-game layout probe: PASS. At 1920×1080, left 570×900 at (337,90), right 679×900 at (923,90), gap 16, total width 65.9%, height 83.3%; no duplicate title; no chart button; right window above the dim layer; left content height 799 = scroll page 799.
- Probe also confirmed: closing the right window keeps the left window; closing the left window hides both; replay meta and anchors are cleared; live panel height returns to 540; a run without a summary still opens the empty right window.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings.
- User visual check not done.

## [1.7.3] - 2026-11-23

### Fixed
- History replay now shows average damage per turn. The panel uses the `.run` combat-turn total and the persisted damage summary instead of the empty live combat counter.
- `EnergyNextTurnPower` energy is split by each card's application. `Wah Ki` no longer absorbs the energy applied by `Ki Rest` and other cards.
- Ancient event sources such as `VAKUU` and `PAEL` now use the `ancients` localisation table and display `瓦库` / `佩尔` in Chinese and `Vakuu` / `Pael` in English.

### Verification
- v0.113.1 issue probe: 4/4 PASS. Energy layers `WAH_KI=1`, `KI_REST=5`; replay damage 4118 over 114 turns displayed `36.1`; CN/EN ancient names passed.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; both DLLs share SHA-256 `7749d2e3549a270b58ea9b10882d620a6f6a15ac8fef9168b0acbd14181d7e56`.
- User visual check not done.

## [1.7.2] - 2026-11-22

### Fixed
- Contribution labels, career names, run-history names, shop names, and other `NameLookup` call sites no longer show raw localisation placeholders such as `{MelodyWaText}` when a third-party mod rewrites card titles.
- Display names now use SmartFormat first, then a plain-text conversion that removes images and BBCode. If a mod uses image-only melody titles, the raw title is rebuilt with the correct CN/EN melody short name.
- English UI no longer mixes Chinese melody names from the game's current language table.

### Verification
- v0.113.1 probe with `FoolMelodyReplacer` 0.3.2: CN 7/7 PASS, EN 7/7 PASS; `NameLookup.Card` returned `哇 交响乐`, `啾 就绪`, `哇 叽`, `Wah Symphony`, `Cho Ready`, and `Wah Ki` with no placeholders or BBCode.
- Raw titles still contain `{MelodyWaText}` before formatting, which proves the probe exercised the third-party rewrite path.

## [1.7.1] - 2026-11-22

### Fixed
- Map hover panels now disappear when the mouse leaves the map point. `NMapScreen._Input` checks the pointer on mouse motion, and `NMapPoint.MouseExited` removes the panel independently of Godot focus.
- Showing a new map hover panel now closes every other map point panel, so consecutive hovers cannot accumulate.
- Existing cleanup on map close, cleanup, reopen, and map replacement is retained.

### Verification
- v0.113.1 probe: first hover `1`, second hover `1` with the first removed, pointer leave `0`; 4/4 PASS.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings.
- Installed v0.113.1 load check: one `Stats the Spire (Local) v1.7.1 initializing...`; `NMapScreen._Input` patch present.

## [1.7.0] - 2026-11-22

### License
- The maintenance repository and the 1.7.0 output package are released under the MIT License. See `LICENSE`.

### Added
- `PetAbsorbed`: actual HP lost by Osty or Wuppy while absorbing damage for the player. Osty absorption still uses the LIFO summon-source stack; Wuppy absorption is attributed to the `WUPPY` parent row.
- `PetWasted`: remaining Osty HP destroyed by Bone Shards or Sacrifice. It is shown as a separate red `宠物损耗` row and subtracted from total defense.
- Legacy data migration: `SourceType: "osty"` becomes `pet`; old Osty `EffectiveBlock` moves to `PetAbsorbed`; identifiable negative `EffectiveBlock` moves to `PetWasted`.

### Changed
- `EffectiveBlock` now means real block only. Osty HP absorption no longer enters it.
- The old deferred Osty-death negative-defense path is removed. Player-death cleanup and non-BoneShards/Sacrifice deaths produce no `PetWasted`.
- Pet rows share `[宠]`, pet color, and the existing defense section; Osty keeps summon-card sub-bars, Wuppy has a parent row only.

### Verified
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; logs `8.TEST/1.7.0/build-v113-final2.log`, `build-v111-final2.log`.
- Offline migration probe: 5/5 PASS; log `8.TEST/1.7.0/migration-probe.log`.
- Tracker probe: Osty LIFO, BoneShards/Sacrifice waste, player-death guard, Wuppy callback, and TotalDefense PASS; logs `8.TEST/1.7.0/tracker-probe-owner-guard.log`, `tracker-probe-callback.log`.
- v0.113.1 in-game probe: 51/51 PASS. Real Wuppy absorbed 3 HP and excluded 7 overkill; healed BoneShards used actual HP 20 (stack 10) and wrote `PetWasted=20`; Sacrifice used actual HP 12 (stack 7) and wrote `PetWasted=12`; `EffectiveBlock` stayed 0. Damage rows, sub-cost bars, UI rows, and colors passed; log `8.TEST/1.7.0/petgame-live-15211-58d43131.log`.
- Final low-residual fixes: standalone self-damage rows keep the source name; `PetWasted` always writes to the top-level killer-card bucket so generated/potion cards cannot disappear as orphan sub-entries.
- Focused re-test: 34/34 PASS for standalone self-damage name, generated-card top-level waste, damage rows, sub-cost split, and bar scale; log `8.TEST/1.7.0/petgame-focused-f25f0778.log`.
- v0.111.1 runtime: UI-only 34/34; first-combat probe 53/53. Real Osty absorbed 4 HP; BoneShards used actual HP 20 (stack 16) and wrote `PetWasted=20`; Sacrifice used actual HP 12 (stack 7) and wrote `PetWasted=12`. Wuppy is absent and was skipped; log `8.TEST/1.7.0/v111-petprobe-live-5c-stdout.log`.
- v0.111.1 full run: 49 floors, 3 acts, 29 combat files matching 29 combat map points, no duplicates, 38 summary sources, `live` cleared, exit code 0. AutoSlay abandoned at the final boss, so the history is `win=false`; `UNTRACKED` block was 302 and needs Oracle comparison. Log `8.TEST/1.7.0/v111-autoslay-gated-62005-stdout.log`.
- Final DLL SHA-256 `f25f0778eb842c675f1aa72e9da7cda4b4270a58ea5600a88c613c32e5140e85`, 568,320 bytes.
- Not verified: victory settlement on v0.111.1; event-stream Oracle comparison for v0.111.1; natural Necrobinder run on v0.111.1 (probe character was Defect and injected Osty); manual visual acceptance.

## [1.6.1] - 2026-11-22

### Fixed
- No-reward event combat (for example the Battleworn Dummy) now saves at `CombatRoom.Exit`, before `CombatManager.Reset`. The no-reward `ProceedWithoutRewards` path exits the room before `EndCombatInternal` reaches `CombatEnded`, so the old save trigger was skipped in non-interactive and instant modes.
- Enemy attacks on Wuppy/other non-Osty pets no longer count as player damage. Wuppy's Loyalty redirects those hits to the pet; the old path put them under `UNTRACKED`.
- `EnnuiPower.ModifyHandDraw` extra cards now enter `CardsDrawn` through a runtime-optional postfix; v0.111.1 skips the patch safely.

### Verified
- v0.113.1 seed 62003: floor 45 wrote `combat_45_1.json` with 1 test-injected source; 29 combat files, no duplicate floor; victory, exit 0; log `8.TEST/1.6.0/exitfix6-62003-stdout.log`.
- v0.113.1 and v0.111.1 Release builds: 0 errors, 7 existing nullable warnings; logs `8.TEST/1.6.0/build-v113-exitfix-release.log`, `build-v111-exitfix-release.log`.
- v0.113.1 seed 62005 with Fool probe: `UNTRACKED` damage 0; `ENNUI_POWER` hand draws match oracle; log `runtimefix-62005-stdout.log`, compare `runtimefix-compare-fool.txt`.
- v0.113.1 standard seed 62005: 49 floors, `UNTRACKED` 0; process cleanup timed out after the run, data complete; compare `runtimefix-compare-standard.txt`.
- Not verified: normal GUI event-combat visual acceptance; test-only `EventSourceProbe` is not shipped.

## [1.6.0] - 2026-11-22

### Added
- `AttributionGapPatch` for confirmed 1.6.0 relic/power source gaps: Belt Buckle, Ruined Helmet, Snecko Skull, Unsettling Lamp, Tungsten Rod, Beating Remnant, Brilliant Scarf, Bookmark.
- `FoolContentPatch` with 34 runtime-optional hooks for 16 Fool power cards, 15 Fool relics, God Byrd, and Wuppy's Loyalty.
- Deterministic `AttributionProbe` for first-heal placement, forge-log consumption, upgrade-block split, and pending-draw cleanup.

### Fixed
- Real damage guard uses async-local depth and binds the v0.113.1 `DamageTargetData` root overload; v0.111.1 keeps the 7-parameter fallback.
- Non-drawing relic/power hooks no longer leave a pending draw source; pending draw is cleared at hook/turn/combat boundaries.
- Block pool is cleared only when block is actually zero, preserving Barricade/Blur/Self-Forming Clay block.
- Pantograph and Bath Robes heal hooks run with relic context; post-victory Burning Blood/Black Blood/Meat on the Bone heals land in the just-ended combat.
- Osty death is observed through the collection `Kill` overload once.
- Defeat flushes the final combat before run finalization; victory and defeat both save and display through `CombatManager.CombatEnded`.
- Energy/star gains are recorded from the actual `PlayerCombatState` change with local-player filtering.
- No-star-cost cards clamp canonical stars to zero; auto-played cards do not claim cost savings.
- Sovereign Blade forge sub-bars consume their forge log; generated-card origins use the live power/relic/potion context; upgrade block no longer double counts.

### Verified
- v0.111.1 and v0.113.1 Release builds: 0 errors, 7 existing nullable warnings; final 1.6.0 DLL is 563,200 bytes, SHA-256 `c206f9dd00a30384f7142525a52d37024cb3c82072577e95104d11f54e44be9e`.
- Final v1.6.0 DLL load: `Stats the Spire (Local) v1.6.0 initializing...`; `FoolContent 34 hooks installed, 0 skipped`; AutoSlayer selected `CHARACTER.FOOL` for seed 63001; log `8.TEST/1.6.0/final-load-63001-stdout.log`.
- v0.113.1 standard AutoSlayer seed 62005: victory, Silent, Standard, act 3/3, floor 49; 29 combats, 31 combat files, 53 summary sources; log `8.TEST/1.6.0/v113.1-autoslay-62005-stdout.log`.
- v0.113.1 Fool live probe seed 62003: victory, Ironclad, act 3/3, floor 48; 28 combats, 97 summary sources, 7 shop purchases; 15 Fool relics added and 18 Fool powers applied; log `8.TEST/1.6.0/v113.1-foolprobe-62003c-stdout.log`.
- v0.113.1 Fool hook context check: 18/18 powers and 15/15 relics PASS; log `8.TEST/1.6.0/v113.1-foolprobe-context-62999-stdout.log`.
- v0.111.1 `AttributionProbe`: 10/10 PASS (`RESULT PASS`) on final code, log `8.TEST/1.6.0/attribution-probe-v111-15-stdout.log`; final rerun `v111-15` exited 0.
- v0.111.1 mod initialization: `RealDamageGuard patched v0.111 7-param`; `OstyDeathPatch patched collection Kill(Creature, bool)`; all 34 Fool targets skipped on the older game.
- Not verified: manual F8 press, pause-menu settings page, and visual acceptance of the new counters.

## [1.5.2] - 2026-11-21

### Added

- Runtime patch inventory (`PatchInventory`) listing every bound target and patch class.
- One-shot pending power-source override for pale-blue-dot's delayed `DrawCardsNextTurnPower` apply.
- Atomic JSON writes with `.corrupt-*` quarantine for unreadable contribution, shop, live, and career files.

### Fixed

- Pale blue dot's next-turn draw is now credited to `PALE_BLUE_DOT`, not the fifth attack card; amount 1 and 2 probes pass.
- Run-history popup closes when the submenu hides, Esc closes only the popup, and replay data is cleared when the contribution panel hides.
- Contribution and intent panels hide on run end, abandon, save-quit, new run, and defeat.
- `live.json` writes are coalesced with a 1 s debounce and force-flushed at combat end and save-quit.
- Generated and native cards with the same source id no longer merge into a doubled summary entry.
- White Beast Statue shows 100% in boss rooms.
- Path card purchases use the shop sidecar for both colored and colorless cards.
- Career cache preserves `DeathSource`; abandoned runs display `ABANDONED`.
- Card/relic bundles stay global when a character filter is selected.
- Data-directory failures no longer prevent startup; manual patch blocks are independently isolated; intent metadata initializes after Harmony.

### Removed

- `PaleBlueDotDrawCompatPatch` (wrong target: `PaleBlueDotPower.ModifyHandDraw`).
- `CardRemovalPatch`, `CardUpgradePatch`, `EventOptionPatch`, and the no-op `SelectCard` hook.
- Empty `CombatHistory.PowerReceived` hook.
- Automatic 90-day contribution cleanup.

### Security

- Test logs and standard-output files under `8.TEST` are ignored.
- Test logs and old release DLLs containing the builder profile path are removed from published Git history.
- Release builds use a source path map, no PDB, and contain no `C:\Users\` path.

### Verified

- v0.113.1 persistence regression probe: duplicate merge, corrupt quarantine, atomic write, career source, abandoned cause, shop path buckets all PASS.
- v0.113.1 PaleBlueDot probes: amount 1 and amount 2 both PASS; first draw count matches and source is `PALE_BLUE_DOT`.
- v0.113.1 UI lifecycle probe: popup close, Esc, replay clear all PASS.
- v0.113.1 map probe: `MapFixProbe PASS`; no `Child is not a child` error.
- v0.111.1 and v0.113.1 Release builds: 0 errors, 7 existing nullable warnings.
- v0.111.1 runtime recheck was not possible with the current single-install copy: the copied launcher still reports v0.113.1 and RitsuLib selects its v0.113 variant. The assembly build and prior v0.111.1 evidence remain available.

## [1.5.1] - 2026-11-20

### Fixed

- Legacy shop purchases loaded from a 1.4.4-or-earlier save are now copied into the current `{StartTime}_{seed}/shop_purchases.json` at run finalization. The legacy file is not moved or deleted.
- Corrupt `mod_prefs.json` and `settings.json` now log a `[StatsTheSpire][Config]` warning and fall back to defaults. Missing files and unknown keys do not warn.
- `manifest.json` now requires game version `0.111.1` instead of the untested `0.111.0`.

### Changed

- The original 90-day cleanup remains active for both per-run directories and legacy flat files. SPEC 2.0 (`SP-057`) records this as intentional behavior.
- Version bumped to 1.5.1.

### Verified

- v0.113.1 build: 0 errors, 7 nullable warnings.
- v0.111.1 assembly build: 0 errors, 7 nullable warnings.
- v0.113.1 compatibility probe: legacy shop load 2 entries; finalization produced a new `shop_purchases.json` with 2 entries; the legacy file remained; `legacy-copy PASS`.
- v0.111.1 compatibility probe: main mod initialized; legacy shop load 2 entries; finalization copied 2 entries; the legacy file remained.
- v0.111.1 standard AutoSlayer (seed 81111): 23 combat files, 62 summary sources, 14 purchases. AutoSlayer hit its 49-floor limit and finalized the run as abandoned; `live.json` and `shop_offers.json` were removed.
- Corrupt `mod_prefs.json`: one warning, default fallback.
- Corrupt `settings.json`: one warning, filter fallback to `character_filter_mode=auto` and `min_ascension=null`.
- Test settings restored: `mod_prefs.json` SHA-256 matched the backup; the test-created `settings.json` was removed.
- Final artifact: 540,160 bytes; SHA-256 `ca9ee135b5260ae28abd08aabd50b8defaf8c4f0289e9e472e8c1a067ae18e19`.

## [1.5.0] - 2026-11-20

### Added

- RitsuLib settings page for language, intent-panel scale, 8 feature toggles, and the contribution-panel hotkey.
- Rebindable contribution-panel runtime hotkey; default F8.
- `RunIdentity` and `RunStorage`; per-run data directory `{StartTime}_{seed}`.
- `meta.json`, sequenced combat files, and legacy read-only fallback.

### Fixed

- v0.111.1 did not fire the metrics-upload event for victory or defeat runs. All run endings now finalize through the `CreateRunHistoryEntry` postfix.
- Duplicate finalization is blocked by `_finalizedRunKey`; on v0.113.1 the postfix finalizes first and the later native event path is skipped.

### Changed

- Contribution, shop purchase, shop offer, live state, and history replay now use `StartTime + seed` instead of seed alone.
- New runs create a per-run directory and do not load same-seed old data.
- Saved runs load only their own RunKey; legacy seed files remain readable.
- Plugin manifest now requires `STS2-RitsuLib` 0.6.14.
- Package reference uses `STS2.RitsuLib` 0.6.14; RitsuLib assemblies are not copied into this mod.
- Version bumped to 1.5.0.

### Removed

- `FilterPanel` and the F7 frame-polling panel.
- F8 frame polling; RitsuLib handles hotkey routing and text-input suppression.

### Verified

- v0.113.1 build: 0 errors, 7 nullable warnings.
- v0.111.1 assembly build: 0 errors, 7 nullable warnings.
- v0.113.1 RitsuLib settings page: 1 page, 2 sections, 11 entries; main-menu open request succeeded.
- v0.113.1 binding persistence: language, intent scale, and PotionOdds toggle wrote and restored; `mod_prefs.json` kept the new keys.
- v0.113.1 hotkey: F8 registered; F9 rebind succeeded; F8 restored; invalid binding rejected; text/console suppression enabled.
- v0.113.1 same-seed runs: 61111 produced StartTime 1795107016 and 1795107502, 27 combat files, 72 SourceDto entries, 14 purchases each; the second run did not load the first run.
- v0.113.1 history: both 61111 histories resolved to their own RunKey; 51111 used the legacy summary with 75 sources.
- v0.113.1 career: all 201/187, standard 199/185, multiplayer 2, Fool 15/13.
- v0.111.1 RitsuLib: compatibility branch 0.111.0 loaded; settings page built with 2 sections and 11 entries; language, scale, and toggle bindings wrote back; F9 and F8 rebinds succeeded; invalid binding rejected.
- v0.111.1 finalization: first victory run exposed a missing `OnMetricsUpload` event. All run endings now finalize through the `CreateRunHistoryEntry` postfix, with duplicate-finalization protection.
- v0.111.1 abandoned run 71112: 26 combats, 73 summary sources, 10 purchases; `live.json` and `shop_offers.json` removed.
- v0.111.1 victory run 71111: 27 combats, 66 summary sources, 11 purchases; `live.json` and `shop_offers.json` removed.
- v0.111.1 same-seed runs: two `71111` RunKeys produced separate directories; the older incomplete directory did not enter the new summary.
- v0.113.1 final DLL: seed 71113 victory, 12 combats, 60 summary sources; `live.json` and `shop_offers.json` removed; duplicate finalization was intercepted.
- Final artifact: 539,136 bytes; SHA-256 `849001d91dd68219f3073e1188ee740a2839d7c484685a074fdbeb1204ccc431`.
- Physical key and visual checks: pending.

## [1.4.4] - 2026-11-19

### Fixed

- `ContributionPersistence.AssembleFromCombats` 现在跳过 `{seed}_shop_purchases.json`。该文件是 `LocalShopPurchase` 数组，不是 `ContributionDoc`；旧代码会因此捕获一次 `JsonException` 并记录警告。
- 移除 `ContributionPersistence: load ..._shop_purchases.json failed` 日志噪声。

### Changed

- 版本号升级到 `1.4.4`。

### Verified

- v0.111.1：构建 0 错误、7 个可空警告。
- v0.113.1：构建 0 错误、7 个可空警告。
- v0.113.1：完整实机胜利（种子 51111）；26 场战斗、3 家商店、9 条购买；汇总 75 个来源。
- v0.113.1：无 `_shop_purchases` 警告。
- 聚焦探针：1.4.3 产生 1 条警告；1.4.4 无警告；两版均返回 `sources=1`。

## [1.4.3] - 2026-11-19

### Fixed

- `RealDamageGuardPatch` 改为运行时选择 `CreatureCmd.Damage` 重载：v0.111 使用 7 参数版本，v0.113 使用 8 参数版本。
- 修复 v0.111.1 上 `Harmony` 因找不到 8 参数目标而放弃整个伤害守卫补丁的问题。

### Changed

- 版本号升级到 `1.4.3`。

### Verified

- v0.111.1：构建、加载、3 个 Act 的战斗与商店流程、生涯统计、愚者历史读取、界面构造。
- v0.113.1：1.4.3 未复测；1.4.2 的 8 参数路径已在该版本验证。

## [1.4.2] - 2026-11-19

### Fixed

- 商店库存读取改为运行时探测：v0.111 使用 `MerchantRoom.GetLocalInventory`，v0.113 使用 `RunManager.MerchantSynchronizer`。
- 源码同时通过 v0.111.1 与 v0.113.1 游戏程序集编译。

### Changed

- 版本号升级到 `1.4.2`。

## [1.4.1] - 2026-11-19

### Added

- 生涯统计角色筛选加入「愚者」；角色列表改为运行时读取 `ModelDb.AllCharacters`。
- 愚者卡牌、遗物与角色本地化名称。
- v0.113 的「恐惧」「极速」对局模式筛选。
- 个人 fork 维护分支源码。

### Changed

- 角色筛选只统计本地玩家为所选角色的历史。
- 对局模式按 `GameMode` 名称匹配，不再按枚举数值匹配。
- 卡牌生成钩子按运行时方法签名注册，移除 `STS2_GE_V105` 编译期分支。
- 版本号升级到 `1.4.1`。

### Fixed

- v0.111 的 `Custom=3` 与 v0.113 的 `Dread=3` 数值冲突。
- 英文界面未知角色显示原始 `char.*` 键。
- 卡牌生成来源补丁在 v0.113 注册失败。

## [1.4.0] - 2026-11-19

### Added

- 生涯统计对局模式筛选：全部、标准、自定义、每日、多人。
- 生涯统计每局平均用时、卡组大小、遗物数、卡牌类型与稀有度。
- 贡献面板拖动缩放与尺寸持久化。
- 药水掉落、卡牌掉落独立功能开关。
- 意图面板缩放设置。
- Fiddle、PaleBlueDot、VoidForm 贡献归因补丁。
- Neow 选项池动态补充。

### Changed

- 源码基线切换为公开仓库 `reddots1453/STS2mod-Stats_the_Spire`。
- 游戏程序集引用改为 `STS2GameDir` 构建属性。
- 版本号升级到 `1.4.0`。

### Removed

- 联网更新器、上传提示、历史导入、离线队列与服务器配置。

### Fixed

- 适配 Slay the Spire 2 v0.113.1：
  - `RunManager` 单人/多人启动方法改名。
  - `TemporaryStrengthPower.AfterSideTurnEnd`。
  - 商店库存改从 `MerchantSynchronizer` 读取。
  - 伤害修正方法新增 `CardPlay?` 参数。
  - `OutbreakPower` 改为运行时探测。

## [1.1.0] - 2026-05-08

### Added

- v0.105.0 Beta 兼容。
- 个人生涯统计「最近对局」筛选。

### Fixed

- Infused Core orb 值修饰器追踪。
- 荆棘/火焰屏障多源归因。
- Sword Sage Replay 1 后 FORGE:BASE。
- F7 功能开关持久化。

## [1.0.1] - 2026-05-06

### Fixed

- 怪物意图状态机面板残留。
- save/load 后平均每回合伤害数据失真。

## [1.0.0] - 2026-05-05

### Added

- 本地版初始发布：战斗贡献、生涯统计、意图状态机、商店价格、概率提示、功能开关、中英双语。

### Removed

- 社区版服务器通信、上传下载、社区统计对比。
