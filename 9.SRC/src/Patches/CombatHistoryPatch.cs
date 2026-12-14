using CommunityStats.Collection;
using CommunityStats.Util;
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

using CombatStateType = MegaCrit.Sts2.Core.Combat.ICombatState;

namespace CommunityStats.Patches;

// ═══════════════════════════════════════════════════════════
// Core combat history hooks
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class CombatHistoryPatch
{
    /// <summary>
    /// True when <paramref name="player"/> is the local player. In single-
    /// player (NetId == null), the only player is always local. In multi-
    /// player, checks against LocalContext.NetId.
    /// </summary>
    public static bool IsLocalPlayer(Player? player)
    {
        if (player == null) return false;
        if (LocalContext.NetId.HasValue)
            return LocalContext.IsMe(player);
        return true; // single-player: the one player IS local
    }

    public static bool IsLocalCreature(Creature? creature)
        => creature != null && creature.IsPlayer && IsLocalPlayer(creature.Player);

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayStarted))]
    [HarmonyPostfix]
    public static void AfterCardPlayStarted(CombatStateType combatState, CardPlay cardPlay)
    {
        Safe.Run(() =>
        {
            var card = cardPlay.Card;
            // Multiplayer: only track cards played by the local player.
            if (!IsLocalPlayer(card?.Owner)) return;

            var cardId = card?.Id.Entry;
            if (cardId != null)
                CombatTracker.Instance.OnCardPlayStarted(cardId, card!.GetHashCode(), cardPlay.IsAutoPlay);

            // NEW-1/NEW-2: Centralized cost savings attribution at play time
            if (card != null)
            {
                int canonicalEnergy = card.EnergyCost.Canonical;
                // No-star-cost cards report CanonicalStarCost = -1. The actual
                // StarsSpent is clamped to 0, so using the raw value would
                // manufacture "-1 star" savings for Snecko-family sources.
                int canonicalStars = Math.Max(0, card.BaseStarCost);
                int energySpent = cardPlay.Resources.EnergySpent;
                int starsSpent = cardPlay.Resources.StarsSpent;
                bool costsX = card.EnergyCost.CostsX;

                CombatTracker.Instance.AttributeCostSavings(
                    card.GetHashCode(), canonicalEnergy, energySpent,
                    canonicalStars, starsSpent, costsX, cardPlay.IsAutoPlay);
            }
        });
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardPlayFinished))]
    [HarmonyPostfix]
    public static void AfterCardPlayFinished(CombatStateType combatState, CardPlay cardPlay)
    {
        Safe.Run(() =>
        {
            if (!IsLocalPlayer(cardPlay.Card?.Owner)) return;
            CombatTracker.Instance.OnCardPlayFinished();
            // Round 9 round 33: real-time refresh always fires regardless of
            // the ContributionPanel toggle (which now only gates auto-open
            // after combat). The handler in ContributionPanel still bails
            // when the panel isn't visible, so cost is negligible.
            CombatTracker.Instance.NotifyCombatDataUpdated();
        });
    }

    // Sync block pool when block is naturally cleared at turn start.
    // Hook.AfterBlockCleared fires unconditionally after Creature.AfterTurnStart,
    // even when Barricade / Blur / Self-Forming Clay prevented the clear. Only
    // drop the pool when the creature's block is actually gone; otherwise the
    // retained block must still absorb and be credited later.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterBlockCleared))]
    [HarmonyPrefix]
    public static void BeforeBlockCleared(Creature creature)
    {
        Safe.Run(() =>
        {
            if (creature == null || creature.Block > 0) return;
            if (IsLocalCreature(creature))
                ContributionMap.Instance.ClearBlockPool();
        });
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.DamageReceived))]
    [HarmonyPostfix]
    public static void AfterDamageReceived(CombatStateType combatState,
        Creature receiver, Creature? dealer, DamageResult result, CardModel? cardSource)
    {
        Safe.Run(() =>
        {
            // Multiplayer: ignore damage involving another player's creature/card.
            if (receiver.IsPlayer && !IsLocalCreature(receiver)) return;
            if (dealer != null && dealer.IsPlayer && !IsLocalCreature(dealer)) return;
            if (cardSource?.Owner != null && !IsLocalPlayer(cardSource.Owner)) return;

            var isPlayerReceiver = receiver.IsPlayer;
            var cardSourceId = cardSource?.Id.Entry;

            // Detect Osty as dealer or receiver. Wuppy is matched by model ID
            // so v0.111.1 never references the v0.113-only Wuppy type.
            bool isOstyDealer = dealer != null && dealer.Monster is Osty;
            bool isOstyReceiver = receiver.Monster is Osty;
            bool isWuppyReceiver = receiver.Monster?.Id.Entry == "WUPPY";
            bool isWuppyRedirect = isWuppyReceiver
                && dealer?.Side == CombatSide.Enemy
                && IsLocalPlayer(receiver.PetOwner);

            // Enemy-vs-enemy and enemy-vs-pet damage is not player contribution.
            // Wuppy is the exception when its Loyalty redirects a local player's
            // incoming attack; that HP loss is pet absorption. Osty is exempt
            // because its absorb path is a deliberate defense contribution.
            if (dealer != null && dealer.Side == CombatSide.Enemy
                && !isPlayerReceiver && !isOstyReceiver && !isWuppyRedirect)
                return;

            // Mark this result as processed so KillingBlowPatcher won't double-count
            CombatTracker.Instance.MarkDamageResultProcessed(
                System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(result));

            // Skip damage attribution for enemies in an invincible phase
            // (ShowsInfiniteHp flag) — see CombatTracker.OnDamageDealt for
            // rationale. Still pass through so encounter tracking / damage
            // dedup run normally; only the enemy-side damage ledger is
            // suppressed.
            bool invincible = !isPlayerReceiver && receiver.HpDisplay.IsInfinite();

            CombatTracker.Instance.OnDamageDealt(
                result.TotalDamage,
                result.BlockedDamage,
                cardSourceId,
                isPlayerReceiver,
                receiver.GetHashCode(),
                dealer?.GetHashCode() ?? 0,
                isOstyDealer: isOstyDealer,
                isOstyReceiver: isOstyReceiver,
                skipEnemyDamageAttribution: invincible,
                isWuppyReceiver: isWuppyRedirect);

            if (isPlayerReceiver && result.WasTargetKilled)
                CombatTracker.Instance.OnPlayerDied();

            // Defense attribution: Weak on enemy attacker reduces damage to player
            if (isPlayerReceiver && dealer != null && result.TotalDamage > 0)
            {
                var weakPower = dealer.GetPower<WeakPower>();
                if (weakPower != null)
                {
                    // Fix-2: Compute actual weak multiplier including PaperKrane/Debilitate
                    decimal weakMult = 0.75m;
                    if (receiver?.Player != null)
                    {
                        var krane = receiver.Player.GetRelic<PaperKrane>();
                        if (krane != null) weakMult -= 0.15m;
                    }
                    var debilitate = dealer.GetPower<DebilitatePower>();
                    if (debilitate != null)
                        weakMult = 1m - (1m - weakMult) * 2m; // doubles the reduction
                    // Floor at 0.1 to avoid division issues
                    if (weakMult < 0.1m) weakMult = 0.1m;

                    CombatTracker.Instance.OnWeakMitigation(
                        result.TotalDamage, dealer.GetHashCode(), (float)weakMult);
                }

                // Colossus mitigation is now tracked in EnemyDamageIntentPatch.AfterModifyDamage_Enemy
                // (at ModifyDamage stage, before block consumption)
            }

            // Round 9 round 53: fire real-time UI refresh when the player
            // takes damage. Without this, out-of-turn enemy attacks (intent
            // fires between turns or mid-action) updated the tracker's block
            // / mitigation data but the contribution panel stayed stale until the next
            // card play. Only fire on player receiver to avoid spamming the
            // event for every enemy-damaged-enemy hit.
            if (isPlayerReceiver)
            {
                CombatTracker.Instance.NotifyCombatDataUpdated();
            }
        });
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.BlockGained))]
    [HarmonyPostfix]
    public static void AfterBlockGained(CombatStateType combatState,
        Creature receiver, int amount, ValueProp props, CardPlay? cardPlay)
    {
        Safe.Run(() =>
        {
            if (!IsLocalCreature(receiver)) return;
            var cardPlayId = cardPlay?.Card?.Id.Entry;
            CombatTracker.Instance.OnBlockGained(amount, cardPlayId);

            // Round 9 round 33: block gained outside a card play (relic
            // BeforeTurnEnd / AfterBlockCleared, power tick, etc.) wasn't
            // triggering the contribution panel auto-refresh. CardPlayFinished already
            // covers the in-card path, so only fire here when cardPlay is null
            // to avoid double-refreshing during normal card plays.
            if (cardPlay == null)
            {
                CombatTracker.Instance.NotifyCombatDataUpdated();
            }
        });
    }

    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.CardDrawn))]
    [HarmonyPostfix]
    public static void AfterCardDrawn(CombatStateType combatState, CardModel card, bool fromHandDraw)
    {
        Safe.Run(() =>
        {
            if (!IsLocalPlayer(card?.Owner)) return;
            CombatTracker.Instance.OnCardDrawn(fromHandDraw);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Module B: Power indirect effects — set/clear power source context
// Patches PowerModel hook methods so indirect damage/block from powers
// (RagePower, FlameBarrier, FeelNoPain, Plating, Inferno, Juggernaut, Grapple)
// is attributed back to the card that applied the power.
// ═══════════════════════════════════════════════════════════

// 4.18 fix: PowerApplyPatch (AfterApplyInternal) removed in favour of the
// unified DebuffDurationPatch.AfterSetAmount path. Reason: ApplyInternal
// fires AFTER SetAmount has already updated __instance.Amount to the new
// cumulative value, so the only amount our postfix could see was the
// running total. Feeding that into RecordDebuffLayer made each new
// Vulnerable/Poison/etc application's layer carry duration = total stacks
// (e.g. layer #2 had duration 2 instead of the 1 it actually added),
// skewing the FIFO fractions and — combined with per-turn DecrementDebuffLayers
// — eventually collapsing every multi-source debuff to a single surviving
// layer that swallowed all the credit. SetAmount runs first AND has access
// to both __state (prior) and amount (post), so its postfix can compute
// the true delta and feed that to OnPowerApplied. See DebuffDurationPatch
// below for the replacement.

/// <summary>
/// Manual RelicHookContext patcher. Sets/clears _activeRelicId around relic hook methods
/// so indirect effects (healing, damage, block, energy, draw) are attributed to the relic.
/// For hooks that fire during card play (AfterCardPlayed), _activeCardId takes priority
/// in ResolveSource, so relic context only matters for hooks outside card play.
/// </summary>
public static class RelicHookContextPatcher
{
    public static void SetRelicContext(RelicModel __instance,
        out CombatTracker.AttributionContext __state)
    {
        __state = CombatTracker.Instance.CaptureAttributionContext();
        Safe.Run(() =>
        {
            // Multiplayer: only track relics owned by the local player.
            if (!CombatHistoryPatch.IsLocalPlayer(__instance.Owner)) return;

            var relicId = __instance.Id.Entry;
            CombatTracker.Instance.SetActiveRelic(relicId);
            // Do NOT set a pending draw source here. Most relic hooks do not
            // draw, and leaving a pending source behind made the next unrelated
            // non-hand draw inherit this relic. Hooks that really draw execute
            // inside this AsyncLocal relic context, so OnCardDrawn resolves the
            // relic through ResolveSource without any pending state.
        });
    }

    public static void ClearRelicContext(CombatTracker.AttributionContext __state)
    {
        Safe.Run(() => CombatTracker.Instance.RestoreAttributionContext(__state));
    }

    public static void PatchAll(Harmony harmony)
    {
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(RelicHookContextPatcher), nameof(SetRelicContext)));
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(RelicHookContextPatcher), nameof(ClearRelicContext)));

        // ── Healing relics ──
        TryPatch(harmony, typeof(BurningBlood), "AfterCombatVictory", prefix, postfix);
        TryPatch(harmony, typeof(BlackBlood), "AfterCombatVictory", prefix, postfix);
        TryPatch(harmony, typeof(MeatOnTheBone), "AfterCombatVictoryEarly", prefix, postfix);
        TryPatch(harmony, typeof(DemonTongue), "AfterDamageReceived", prefix, postfix);

        // ── Damage relics (outside card play) ──
        TryPatch(harmony, typeof(ScreamingFlagon), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(StoneCalendar), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(ParryingShield), "AfterSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(CharonsAshes), "AfterCardExhausted", prefix, postfix);
        TryPatch(harmony, typeof(ForgottenSoul), "AfterCardExhausted", prefix, postfix);
        TryPatch(harmony, typeof(FestivePopper), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MercuryHourglass), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MrStruggles), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Metronome), "AfterOrbChanneled", prefix, postfix);
        TryPatch(harmony, typeof(Tingsha), "AfterCardDiscarded", prefix, postfix);

        // ── Damage relics (during card play — relic context used for power source recording) ──
        TryPatch(harmony, typeof(Kusarigama), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(LetterOpener), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(LostWisp), "AfterCardPlayed", prefix, postfix);

        // ── Block relics (outside card play) ──
        TryPatch(harmony, typeof(CloakClasp), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(FakeOrichalcum), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(Orichalcum), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(RippleBasin), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(ToughBandages), "AfterCardDiscarded", prefix, postfix);
        TryPatch(harmony, typeof(IntimidatingHelmet), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(HornCleat), "AfterBlockCleared", prefix, postfix);
        TryPatch(harmony, typeof(CaptainsWheel), "AfterBlockCleared", prefix, postfix);
        TryPatch(harmony, typeof(GalacticDust), "AfterStarsSpent", prefix, postfix);

        // ── Block relics (during card play) ──
        TryPatch(harmony, typeof(DaughterOfTheWind), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(OrnamentalFan), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(Permafrost), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(TuningFork), "AfterCardPlayed", prefix, postfix);

        // ── Energy relics ──
        TryPatch(harmony, typeof(ArtOfWar), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(IvoryTile), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(Nunchaku), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(PaelsTears), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Candelabra), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Chandelier), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Lantern), "AfterSideTurnStart", prefix, postfix);
        // HappyFlower moved its energy grant from AfterSideTurnStart
        // (v0.113) to BeforeSideTurnStart + AfterPlayerTurnStartEarly
        // (v0.114). Patch the early player-turn hook on 0.114 so the
        // energy still receives the relic as its source.
        Safe.TryPatchFirst(harmony, typeof(HappyFlower),
            new[] { "AfterSideTurnStart", "AfterPlayerTurnStartEarly" },
            prefix, postfix, "[RelicPatch]");
        Safe.TryPatchFirst(harmony, typeof(FakeHappyFlower),
            new[] { "AfterSideTurnStart", "AfterPlayerTurnStartEarly" },
            prefix, postfix, "[RelicPatch]");
        TryPatch(harmony, typeof(GremlinHorn), "AfterDeath", prefix, postfix);

        // ── Draw relics ──
        TryPatch(harmony, typeof(CentennialPuzzle), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(GamePiece), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(IronClub), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(JossPaper), "AfterCardExhausted", prefix, postfix);
        // Pendulum's current game behavior: `AfterPlayerTurnStart` every N
        // turns, draws a card when counter wraps to 0. The old `AfterShuffle`
        // hook doesn't exist on this Pendulum override at all — patch would
        // silently bind to nothing and the draw attributed to UNTRACKED.
        Safe.TryPatchFirst(harmony, typeof(Pendulum),
            new[] { "AfterPlayerTurnStart", "BeforeHandDraw" }, prefix, postfix, "[RelicPatch]");
        TryPatch(harmony, typeof(BlessedAntler), "BeforeHandDraw", prefix, postfix);

        // ── Power application relics (records relic as power source) ──
        // HandDrill's damage is tracked through the card-play path; the relic
        // does not override AfterDamageGiven on v0.113.1.
        TryPatch(harmony, typeof(Kunai), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(Shuriken), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(RainbowRing), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(RedSkull), "AfterCurrentHpChanged", prefix, postfix);
        TryPatch(harmony, typeof(Akabeko), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(BagOfMarbles), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Brimstone), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(RedMask), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(SlingOfCourage), "AfterRoomEntered", prefix, postfix);

        // ── Stars relic ──
        TryPatch(harmony, typeof(LunarPastry), "AfterSideTurnEnd", prefix, postfix);

        // ── Orb relic ──
        TryPatch(harmony, typeof(EmotionChip), "AfterPlayerTurnStart", prefix, postfix);

        // ── Food relics: +MaxHp on pickup (Catalog §14 Gap #4) ──
        // These trigger CreatureCmd.GainMaxHp inside AfterObtained, which routes to
        // MaxHpGainPatch. Setting relic context here lets the source attribute correctly.
        TryPatch(harmony, typeof(Pear), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(Strawberry), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(Mango), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(FakeMango), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(NutritiousOyster), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(LeesWaffle), "AfterObtained", prefix, postfix);

        // ── Food relics: heal on pickup / per-room / per-turn (Catalog §14 Gap #4) ──
        TryPatch(harmony, typeof(FakeLeesWaffle), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(BloodVial), "AfterPlayerTurnStartLate", prefix, postfix);
        TryPatch(harmony, typeof(FakeBloodVial), "AfterPlayerTurnStartLate", prefix, postfix);
        TryPatch(harmony, typeof(MealTicket), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(EternalFeather), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(ChosenCheese), "AfterCombatEnd", prefix, postfix);
        TryPatch(harmony, typeof(DragonFruit), "AfterGoldGained", prefix, postfix);

        // ── Relics that LOSE MaxHp on pickup ──
        // These call CreatureCmd.LoseMaxHp inside AfterObtained. The context
        // lets MaxHpLossPatch attribute the actual max-HP decrease to the relic.
        TryPatch(harmony, typeof(LeafyPoultice), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(SereTalon), "AfterObtained", prefix, postfix);

        // ── Combat-start power application relics (Catalog §3 Gap #5) ──
        // Apply Strength/Focus inside AfterRoomEntered → power source must be recorded
        // as the relic so subsequent ModifyDamageAdditive bonuses attribute back here.
        TryPatch(harmony, typeof(Vajra), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(Girya), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(DataDisk), "AfterRoomEntered", prefix, postfix);

        // ── Round 9 batch: §18.1 missing relic-source attribution ──
        // Block: Anchor gives 10 block at combat start.
        TryPatch(harmony, typeof(Anchor), "BeforeCombatStart", prefix, postfix);
        // Indirect damage (Thorns) — same shape as Akabeko/Vajra: apply power inside hook,
        // power source becomes the relic, subsequent reflected damage attributes back.
        TryPatch(harmony, typeof(BronzeScales), "AfterRoomEntered", prefix, postfix);
        // Strength buff for full combat — same shape as Vajra.
        TryPatch(harmony, typeof(EmberTea), "AfterRoomEntered", prefix, postfix);
        // Energy: gain 4 energy at combat start — same shape as Lantern.
        TryPatch(harmony, typeof(VeryHotCocoa), "AfterSideTurnStart", prefix, postfix);
        // Draw: zero-cost draw at start (similar to BagOfMarbles flow).
        TryPatch(harmony, typeof(PowerCell), "BeforeSideTurnStart", prefix, postfix);
        // Draw: free redraw whenever hand is emptied.
        TryPatch(harmony, typeof(UnceasingTop), "AfterHandEmptied", prefix, postfix);

        // ── Round 10 batch: §19.3 unpatched relics (catalog audit) ──
        // Stars: DivineDestiny grants stars on first side turn; DivineRight on room enter.
        TryPatch(harmony, typeof(DivineDestiny), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(DivineRight), "AfterRoomEntered", prefix, postfix);
        // Energy: PaelsFlesh grants energy starting round 3 (same shape as PaelsTears).
        TryPatch(harmony, typeof(PaelsFlesh), "AfterSideTurnStart", prefix, postfix);
        // Heal: LizardTail heals on prevent-death via CreatureCmd.Heal.
        TryPatch(harmony, typeof(LizardTail), "AfterPreventingDeath", prefix, postfix);

        // ── Round 11 batch: §19.3 remaining unpatched relics ──

        // Draw: Pocketwatch draws extra cards if few played this turn.
        TryPatch(harmony, typeof(Pocketwatch), "AfterSideTurnStart", prefix, postfix);
        // Upgrade: Bellows upgrades hand cards on first player turn.
        TryPatch(harmony, typeof(Bellows), "AfterPlayerTurnStart", prefix, postfix);
        // Upgrade: BoneTea upgrades hand on first round (consumes charge).
        // BoneTea relies on the generic turn-start path on v0.113.1; it does
        // not override AfterSideTurnStart.
        // Debuff: TeaOfDiscourtesy adds Dazed cards before combat.
        TryPatch(harmony, typeof(TeaOfDiscourtesy), "BeforeCombatStart", prefix, postfix);
        // Power: FencingManual applies Forge (dexterity) on first turn.
        TryPatch(harmony, typeof(FencingManual), "AfterSideTurnStart", prefix, postfix);
        // Energy: Bread adjusts energy on first turn.
        TryPatch(harmony, typeof(Bread), "AfterSideTurnStart", prefix, postfix);
        // Track: LavaLamp tracks unblocked damage for card upgrade rewards.
        TryPatch(harmony, typeof(LavaLamp), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(LavaLamp), "AfterRoomEntered", prefix, postfix);
        // Extra turn: PaelsEye grants extra turn if no cards played.
        TryPatch(harmony, typeof(PaelsEye), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(PaelsEye), "BeforeSideTurnEndEarly", prefix, postfix);
        TryPatch(harmony, typeof(PaelsEye), "AfterTakingExtraTurn", prefix, postfix);
        TryPatch(harmony, typeof(PaelsEye), "BeforeCardPlayed", prefix, postfix);
        // Post-combat: PaelsTooth grants stored upgraded card after combat.
        TryPatch(harmony, typeof(PaelsTooth), "AfterCombatEnd", prefix, postfix);
        // Damage: PenNib doubles damage of every 10th attack played.
        TryPatch(harmony, typeof(PenNib), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(PenNib), "AfterCardPlayed", prefix, postfix);
        // Card limit + energy: VelvetChoker restricts plays, adds max energy.
        TryPatch(harmony, typeof(VelvetChoker), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(VelvetChoker), "AfterCardPlayed", prefix, postfix);
        // Enemy buff: PhilosophersStone gives enemies Strength on enter.
        TryPatch(harmony, typeof(PhilosophersStone), "AfterCreatureAddedToCombat", prefix, postfix);
        TryPatch(harmony, typeof(PhilosophersStone), "AfterRoomEntered", prefix, postfix);
        // Pickup: PaelsClaw enchants 3 cards with Goopy.
        TryPatch(harmony, typeof(PaelsClaw), "AfterObtained", prefix, postfix);
        // Pickup: PaelsGrowth enchants 1 card with Clone.
        TryPatch(harmony, typeof(PaelsGrowth), "AfterObtained", prefix, postfix);
        // Pickup: PaelsHorn adds 2 Relax cards to deck.
        TryPatch(harmony, typeof(PaelsHorn), "AfterObtained", prefix, postfix);
        // Sacrifice: PaelsWing sacrifice alternative for card rewards.
        TryPatch(harmony, typeof(PaelsWing), "OnSacrifice", prefix, postfix);
        // Pickup: PunchDagger enchants card with Momentum.
        TryPatch(harmony, typeof(PunchDagger), "AfterObtained", prefix, postfix);

        // ── Round 14 v5+ audit: starter + common relics missed by earlier batches ──
        // Necrobinder starter: soul-bind on combat start, energy refund on reset.
        TryPatch(harmony, typeof(BoundPhylactery), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(BoundPhylactery), "AfterEnergyResetLate", prefix, postfix);
        TryPatch(harmony, typeof(PhylacteryUnbound), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(PhylacteryUnbound), "AfterSideTurnStart", prefix, postfix);
        // Defect starter: channels Lightning on combat start.
        TryPatch(harmony, typeof(CrackedCore), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(InfusedCore), "AfterSideTurnStart", prefix, postfix);
        // Block: Gorget grants block on first room enter.
        TryPatch(harmony, typeof(Gorget), "AfterRoomEntered", prefix, postfix);
        // Rest heal boost.
        TryPatch(harmony, typeof(RegalPillow), "AfterRestSiteHeal", prefix, postfix);
        TryPatch(harmony, typeof(RegalPillow), "AfterRoomEntered", prefix, postfix);
        // Energy refund + room enter charge.
        TryPatch(harmony, typeof(VenerableTeaSet), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(VenerableTeaSet), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(FakeVenerableTeaSet), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(FakeVenerableTeaSet), "AfterEnergyReset", prefix, postfix);

        // ── Round 15 relic coverage sweep (relics.md) ──
        // Large batch covering remaining tracked-in-combat relics. Each entry
        // sets _activeRelicId for the duration of the hook so any damage /
        // block / heal / draw side-effect the hook produces attributes back
        // to the relic. Hooks that don't produce combat effects are patched
        // defensively (harmless no-op).

        // Card-pile movement triggers.
        TryPatch(harmony, typeof(BookOfFiveRings), "AfterCardChangedPiles", prefix, postfix);
        TryPatch(harmony, typeof(DarkstonePeriapt), "AfterCardChangedPiles", prefix, postfix);

        // Combat-start / room-enter passives.
        TryPatch(harmony, typeof(OddlySmoothStone), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(Planisphere), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(StoneCracker), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(Pantograph), "AfterRoomEntered", prefix, postfix);
        // Pantograph / BathRobes actually heal in BeforeCombatStart. The
        // AfterRoomEntered hook only sets relic status, so the heal used to
        // fall through to FLOOR_n_REGEN. BathRobes is v0.113-only, so resolve
        // it by name to keep the single DLL loadable on v0.111.
        TryPatch(harmony, typeof(Pantograph), "BeforeCombatStart", prefix, postfix);
        TryPatchTypeName(harmony, "MegaCrit.Sts2.Core.Models.Relics.BathRobes",
            "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(SwordOfJade), "AfterRoomEntered", prefix, postfix);
        // PumpkinCandle does not override AfterRoomEntered on v0.113.1.
        TryPatch(harmony, typeof(PumpkinCandle), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(BigMushroom), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(BigMushroom), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(LoomingFruit), "AfterObtained", prefix, postfix);

        // Power amount modifiers.
        TryPatch(harmony, typeof(SneckoSkull), "AfterModifyingPowerAmountGiven", prefix, postfix);
        TryPatch(harmony, typeof(RuinedHelmet), "AfterModifyingPowerAmountReceived", prefix, postfix);
        TryPatch(harmony, typeof(RuinedHelmet), "AfterCombatEnd", prefix, postfix);

        // Per-attack proc.
        TryPatch(harmony, typeof(BoneFlute), "AfterAttack", prefix, postfix);

        // Vambrace: block bonus on first card each turn.
        TryPatch(harmony, typeof(Vambrace), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(Vambrace), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(Vambrace), "AfterCombatEnd", prefix, postfix);
        TryPatch(harmony, typeof(Vambrace), "AfterModifyingBlockAmount", prefix, postfix);

        // Potion synergy.
        TryPatch(harmony, typeof(ReptileTrinket), "AfterPotionUsed", prefix, postfix);
        TryPatch(harmony, typeof(BeltBuckle), "AfterPotionUsed", prefix, postfix);
        TryPatch(harmony, typeof(BeltBuckle), "AfterPotionProcured", prefix, postfix);
        TryPatch(harmony, typeof(BeltBuckle), "AfterObtained", prefix, postfix);

        // Block-clear trigger.
        TryPatch(harmony, typeof(SparklingRouge), "AfterBlockCleared", prefix, postfix);

        // Damage-received triggers.
        TryPatch(harmony, typeof(SelfFormingClay), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(BeatingRemnant), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(BeatingRemnant), "AfterModifyingHpLostAfterOsty", prefix, postfix);
        TryPatch(harmony, typeof(BeatingRemnant), "BeforeSideTurnStart", prefix, postfix);

        // Auto-play root: WhisperingEarring (Vakuu) plays the first turn.
        // The prefix keeps the relic context alive across the async hook, so
        // every CardCmd.AutoPlay call resolves to WHISPERING_EARRING.
        TryPatch(harmony, typeof(WhisperingEarring),
            "AfterAutoPrePlayPhaseEnteredLate", prefix, postfix);

        // Auto-play root: HistoryCourse copies the last attack played on the
        // previous turn. Its hook fires before the normal card context exists,
        // so the copy would otherwise be credited to the copy itself.
        TryPatch(harmony, typeof(HistoryCourse),
            "AfterAutoPrePlayPhaseEntered", prefix, postfix);

        // Turn start / side turn start triggers.
        TryPatch(harmony, typeof(TwistedFunnel), "BeforeSideTurnStart", prefix, postfix);
        // FuneraryMask does not override AfterSideTurnStart on v0.113.1.
        TryPatch(harmony, typeof(SymbioticVirus), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(OrangeDough), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(BigHat), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Sai), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(Crossbow), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(SealOfGold), "AfterSideTurnStart", prefix, postfix);
        // PollinousCore does not override BeforeSideTurnStart on v0.113.1;
        // its draw bonus is handled by the ModifyHandDraw patch below.
        TryPatch(harmony, typeof(PollinousCore), "AfterCombatEnd", prefix, postfix);
        TryPatch(harmony, typeof(GamblingChip), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(VexingPuzzlebox), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(ChoicesParadox), "AfterPlayerTurnStart", prefix, postfix);

        // After-card-played triggers.
        TryPatch(harmony, typeof(MummifiedHand), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(RazorTooth), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(HelicalDart), "AfterCardPlayed", prefix, postfix);

        // Before-card-played triggers.
        TryPatch(harmony, typeof(ChemicalX), "BeforeCardPlayed", prefix, postfix);

        // Osty-related modifiers.
        TryPatch(harmony, typeof(TungstenRod), "AfterModifyingHpLostAfterOsty", prefix, postfix);
        // TheBoot does not override AfterModifyingHpLostBeforeOsty on v0.113.1.

        // Turn-end / shuffle triggers.
        TryPatch(harmony, typeof(Bookmark), "AfterFlush", prefix, postfix);
        TryPatch(harmony, typeof(TheAbacus), "AfterShuffle", prefix, postfix);

        // Hand draw triggers.
        TryPatch(harmony, typeof(Toolbox), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(NinjaScroll), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(RadiantPearl), "BeforeHandDraw", prefix, postfix);
        Safe.TryPatchFirst(harmony, typeof(ToastyMittens),
            new[] { "BeforeHandDraw", "AfterPlayerTurnStart" }, prefix, postfix, "[RelicPatch]");
        TryPatch(harmony, typeof(JeweledMask), "BeforeHandDraw", prefix, postfix);

        // Stars relic: MiniRegent.
        TryPatch(harmony, typeof(MiniRegent), "AfterStarsSpent", prefix, postfix);
        TryPatch(harmony, typeof(MiniRegent), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MiniRegent), "AfterCombatEnd", prefix, postfix);

        // Orb / magnitude modifiers.
        TryPatch(harmony, typeof(GoldPlatedCables), "AfterModifyingOrbPassiveTriggerCount", prefix, postfix);

        // BurningSticks: exhaust synergy.
        TryPatch(harmony, typeof(BurningSticks), "AfterCardExhausted", prefix, postfix);
        TryPatch(harmony, typeof(BurningSticks), "AfterRoomEntered", prefix, postfix);
        TryPatch(harmony, typeof(BurningSticks), "AfterCombatEnd", prefix, postfix);

        // Rest-site heal modifiers.
        TryPatch(harmony, typeof(StoneHumidifier), "AfterRestSiteHeal", prefix, postfix);

        // PaelsLegion: minion-class Regent relic.
        TryPatch(harmony, typeof(MegaCrit.Sts2.Core.Models.Relics.PaelsLegion), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(MegaCrit.Sts2.Core.Models.Relics.PaelsLegion), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MegaCrit.Sts2.Core.Models.Relics.PaelsLegion), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(MegaCrit.Sts2.Core.Models.Relics.PaelsLegion), "AfterCombatEnd", prefix, postfix);

        // BrilliantScarf / DiamondDiadem / MusicBox / UnsettlingLamp — card-play listeners.
        TryPatch(harmony, typeof(BrilliantScarf), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(BrilliantScarf), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(BrilliantScarf), "AfterCombatEnd", prefix, postfix);
        TryPatch(harmony, typeof(DiamondDiadem), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MusicBox), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(MusicBox), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(MusicBox), "BeforeSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MusicBox), "AfterCombatEnd", prefix, postfix);
        TryPatch(harmony, typeof(UnsettlingLamp), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(UnsettlingLamp), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(UnsettlingLamp), "AfterCombatEnd", prefix, postfix);

        // Regalite: combat enter / card spawn.
        // Regalite does not override AfterCardEnteredCombat on v0.113.1.

        // BookRepairKnife: Doom resurrection heal.
        TryPatch(harmony, typeof(BookRepairKnife), "AfterDiedToDoom", prefix, postfix);

        // SneckoEye / FakeSneckoEye / FakeAnchor: combat start passives.
        TryPatch(harmony, typeof(SneckoEye), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(SneckoEye), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(FakeSneckoEye), "BeforeCombatStart", prefix, postfix);
        TryPatch(harmony, typeof(FakeSneckoEye), "AfterObtained", prefix, postfix);
        TryPatch(harmony, typeof(FakeAnchor), "BeforeCombatStart", prefix, postfix);
    }

    private static void TryPatch(Harmony harmony, Type type, string methodName,
        HarmonyMethod prefix, HarmonyMethod postfix)
    {
        try
        {
            var method = AccessTools.Method(type, methodName);
            if (method == null)
            {
                Safe.Warn($"[RelicPatch] Method not found: {type.Name}.{methodName}");
                return;
            }
            harmony.Patch(method, prefix, postfix);
        }
        catch (Exception ex)
        {
            Safe.Warn($"[RelicPatch] Failed {type.Name}.{methodName}: {ex.Message}");
        }
    }

    /// <summary>
    /// Patch a relic type that only exists in one game version. The type name
    /// is resolved at runtime so the v0.111 build never references v0.113 types.
    /// </summary>
    private static void TryPatchTypeName(Harmony harmony, string typeName,
        string methodName, HarmonyMethod prefix, HarmonyMethod postfix)
    {
        var type = AccessTools.TypeByName(typeName);
        if (type == null)
        {
            Safe.Info($"[RelicPatch] skipped {typeName}.{methodName} (type not present)");
            return;
        }
        TryPatch(harmony, type, methodName, prefix, postfix);
    }
}

/// <summary>
/// Manual PowerHookContext patcher. Patches each power's hook method individually
/// with try/catch so one failure doesn't prevent other powers from being patched.
/// Prefix: sets the active power source on CombatTracker.
/// Postfix: clears the active power source.
/// </summary>
public static class PowerHookContextPatcher
{
    public static void SetPowerContext(PowerModel __instance,
        out CombatTracker.AttributionContext __state)
    {
        __state = CombatTracker.Instance.CaptureAttributionContext();
        Safe.Run(() =>
        {
            var powerOwner = __instance.Owner;
            if (powerOwner != null && powerOwner.IsPlayer && !CombatHistoryPatch.IsLocalCreature(powerOwner))
                return;

            var powerId = __instance.Id.Entry;
            if (string.IsNullOrEmpty(powerId)) return;

            // Resolve source: try the global _powerSources map first (player
            // buffs like Strength / Vigor / DemonForm). For enemy-side
            // debuffs the global map is intentionally empty (Fix 3.1) — fall
            // back to the per-enemy _debuffLayers FIFO head so hooks like
            // StranglePower.AfterCardPlayed (which directly calls
            // CreatureCmd.Damage on its enemy owner) attribute the
            // Unblockable/Unpowered damage back to the card that applied
            // the debuff instead of dropping it as UNTRACKED.
            var source = ContributionMap.Instance.GetPowerSource(powerId);
            if (source == null)
            {
                try
                {
                    var owner = __instance.Owner;
                    if (owner != null && !owner.IsPlayer)
                    {
                        source = ContributionMap.Instance.GetDebuffHeadSource(
                            owner.GetHashCode(), powerId);
                    }
                }
                catch { }
            }

            if (source != null)
            {
                CombatTracker.Instance.SetActivePowerSourceManual(
                    powerId, source.SourceId, source.SourceType);
            }
            else
            {
                // No known source — cache the powerId for indirect damage
                // classification. SetActivePowerSource clears any inherited
                // source id when the map has no entry.
                CombatTracker.Instance.SetActivePowerSource(powerId);
            }

            // Do NOT set a pending draw source here. Most power hooks do not
            // draw, and the stale source leaked onto the next unrelated draw.
            // A hook that really draws executes inside this AsyncLocal power
            // context, so OnCardDrawn resolves it through ResolveSource.
        });
    }

    public static void ClearPowerContext(CombatTracker.AttributionContext __state)
    {
        Safe.Run(() => CombatTracker.Instance.RestoreAttributionContext(__state));
    }

    public static void PatchAll(Harmony harmony)
    {
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(PowerHookContextPatcher), nameof(SetPowerContext)));
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(PowerHookContextPatcher), nameof(ClearPowerContext)));

        // ── Ironclad ──
        TryPatch(harmony, typeof(RagePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(FlameBarrierPower), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(FeelNoPainPower), "AfterCardExhausted", prefix, postfix);
        TryPatch(harmony, typeof(PlatingPower), "BeforeSideTurnEndEarly", prefix, postfix);
        TryPatch(harmony, typeof(InfernoPower), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(InfernoPower), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(JuggernautPower), "AfterBlockGained", prefix, postfix);
        TryPatch(harmony, typeof(CrimsonMantlePower), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(DarkEmbracePower), "AfterCardExhausted", prefix, postfix);
        TryPatch(harmony, typeof(DarkEmbracePower), "AfterSideTurnEnd", prefix, postfix);
        // Fix 3.3 (Round 14 v5): DemonForm applies Str+N at turn start.
        // Without this patch, the Strength apply sees no power context, so
        // the global STRENGTH_POWER source list stays empty, and Strike's
        // ModifierDamage decomposition falls through DistributeByPowerSources
        // to the default "(STRENGTH_POWER, power, total)" fallback, showing
        // "Strength_power" in the attack panel instead of DEMON_FORM.
        TryPatch(harmony, typeof(DemonFormPower), "AfterSideTurnStart", prefix, postfix);
        // Rupture: self-damage during player turn → gain 1 Str per hit.
        // Same symptom as DemonForm — needs power context for the Str apply.
        TryPatch(harmony, typeof(RupturePower), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(RupturePower), "AfterCardPlayed", prefix, postfix);

        // ── Silent ──
        TryPatch(harmony, typeof(PoisonPower), "AfterSideTurnStart", prefix, postfix);
        var outbreakPowerType = AccessTools.TypeByName("MegaCrit.Sts2.Core.Models.Powers.OutbreakPower");
        if (outbreakPowerType != null)
            TryPatch(harmony, outbreakPowerType, "AfterPowerAmountChanged", prefix, postfix);
        TryPatch(harmony, typeof(PanachePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(AfterimagePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(SneakyPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(ViciousPower), "AfterPowerAmountChanged", prefix, postfix);
        TryPatch(harmony, typeof(EnvenomPower), "AfterDamageGiven", prefix, postfix);
        TryPatch(harmony, typeof(NoxiousFumesPower), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(InfiniteBladesPower), "BeforeHandDraw", prefix, postfix);
        // Strangle: BeforeCardPlayed records the per-card amount, AfterCardPlayed
        // calls CreatureCmd.Damage with Unblockable+Unpowered against the enemy
        // owner. Without this patch the extra damage runs with no active
        // context — falling back to the playing card's source ID (or
        // UNTRACKED), so the bonus damage was attributed to whichever card
        // happened to trigger the hook rather than the card that applied
        // Strangle. Setting the active power-source context here lets
        // OnDamageDealt's indirect path resolve to the FIFO head of
        // _debuffLayers[(enemy, "STRANGLE_POWER")] (the applier card).
        TryPatch(harmony, typeof(StranglePower), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(StranglePower), "AfterCardPlayed", prefix, postfix);

        // ── Defect ──
        TryPatch(harmony, typeof(StormPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(HailstormPower), "BeforeSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(AutomationPower), "AfterCardDrawn", prefix, postfix);
        TryPatch(harmony, typeof(IterationPower), "AfterCardDrawn", prefix, postfix);
        TryPatch(harmony, typeof(SubroutinePower), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(SubroutinePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(ConsumingShadowPower), "AfterSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(LoopPower), "AfterPlayerTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(LightningRodPower), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(SpinnerPower), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(CreativeAiPower), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(HelloWorldPower), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(ThunderPower), "AfterOrbEvoked", prefix, postfix);

        // ── Necrobinder ──
        TryPatch(harmony, typeof(DanseMacabrePower), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(CountdownPower), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(HauntPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(PagestormPower), "AfterCardDrawn", prefix, postfix);
        TryPatch(harmony, typeof(ShroudPower), "AfterPowerAmountChanged", prefix, postfix);
        TryPatch(harmony, typeof(SleightOfFleshPower), "AfterPowerAmountChanged", prefix, postfix);
        TryPatch(harmony, typeof(OblivionPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(CallOfTheVoidPower), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(NecroMasteryPower), "AfterCurrentHpChanged", prefix, postfix);
        TryPatch(harmony, typeof(DevourLifePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(SpiritOfAshPower), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(ReaperFormPower), "AfterDamageGiven", prefix, postfix);
        TryPatch(harmony, typeof(SicEmPower), "AfterDamageGiven", prefix, postfix);

        // ── Regent ──
        TryPatch(harmony, typeof(BlackHolePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(BlackHolePower), "AfterStarsGained", prefix, postfix);
        TryPatch(harmony, typeof(ChildOfTheStarsPower), "AfterStarsSpent", prefix, postfix);
        // ParryPower has no AfterSovereignBladePlayed override on v0.113.1.
        TryPatch(harmony, typeof(PillarOfCreationPower), "AfterCardGeneratedForCombat", prefix, postfix);
        TryPatch(harmony, typeof(OrbitPower), "AfterEnergySpent", prefix, postfix);
        // ArsenalPower in the current game: applies StrengthPower to owner on
        // AfterCardGeneratedForCombat (not AfterCardPlayed). Without setting
        // power source context at THAT hook, the Str apply attributes to the
        // card that generated the new card (BladeOfInk, Stoke, etc.) instead
        // of Arsenal. Adding the context patch here fixes attribution.
        TryPatch(harmony, typeof(ArsenalPower), "AfterCardGeneratedForCombat", prefix, postfix);
        TryPatch(harmony, typeof(MonologuePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(MonarchsGazePower), "AfterDamageGiven", prefix, postfix);
        TryPatch(harmony, typeof(SpectrumShiftPower), "BeforeHandDraw", prefix, postfix);
        TryPatch(harmony, typeof(ReflectPower), "AfterDamageReceived", prefix, postfix);
        TryPatch(harmony, typeof(GenesisPower), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(TheSealedThronePower), "BeforeCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(FurnacePower), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(SentryModePower), "BeforeHandDraw", prefix, postfix);

        // ── Next-turn powers ──
        TryPatch(harmony, typeof(BlockNextTurnPower), "AfterBlockCleared", prefix, postfix);
        TryPatch(harmony, typeof(StarNextTurnPower), "AfterEnergyReset", prefix, postfix);

        // ── Round 14 v5 review §2: missing contribution-producing Power hooks ──
        // Ironclad / general card-played triggers that apply Str/Block indirectly.
        TryPatch(harmony, typeof(EnragePower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(GalvanicPower), "AfterCardPlayed", prefix, postfix);
        // Draw / hand-manipulation powers.
        Safe.TryPatchFirst(harmony, typeof(JugglingPower),
            new[] { "AfterCardPlayed", "BeforeCardPlayed" }, prefix, postfix, "[PowerPatch]");
        TryPatch(harmony, typeof(PrepTimePower), "AfterSideTurnStart", prefix, postfix);
        TryPatch(harmony, typeof(MayhemPower), "AfterAutoPrePlayPhaseEntered", prefix, postfix);
        TryPatch(harmony, typeof(StampedePower), "AfterAutoPostPlayPhaseEntered", prefix, postfix);

        // Auto-play roots for card-applied powers that play another card:
        // Hellraiser (draw) and ImitationLearning (copy). LostLutePower
        // already has its context in FoolContentPatch; do not register a
        // second prefix/postfix pair here. That patch also resolves the
        // type by name, so v0.111.1 remains supported without a compile-time
        // reference to LostLutePower.
        TryPatch(harmony, typeof(HellraiserPower), "AfterCardDrawnEarly", prefix, postfix);
        TryPatch(harmony, typeof(ImitationLearningPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(StratagemPower), "AfterShuffle", prefix, postfix);
        // Energy-on-turn-start powers (AfterEnergyReset fires once per player turn).
        TryPatch(harmony, typeof(RadiancePower), "AfterEnergyReset", prefix, postfix);
        TryPatch(harmony, typeof(EnergyNextTurnPower), "AfterEnergyReset", prefix, postfix);
        // Burst / EchoForm duplicate next card plays — treat their effect-setup hook
        // as the attribution context for the duplicated plays.
        TryPatch(harmony, typeof(BurstPower), "AfterModifyingCardPlayCount", prefix, postfix);
        TryPatch(harmony, typeof(BurstPower), "AfterSideTurnEnd", prefix, postfix);
        TryPatch(harmony, typeof(EchoFormPower), "AfterModifyingCardPlayCount", prefix, postfix);
        TryPatch(harmony, typeof(MasterPlannerPower), "AfterCardPlayed", prefix, postfix);

        // ── Thorns ──
        TryPatch(harmony, typeof(ThornsPower), "BeforeDamageReceived", prefix, postfix);

        // ── Block retention / block-clear powers (B2 audit gaps) ──
        // Self-Forming Clay converts cleared block into fresh block; Coolant
        // grants block at side-turn start. Setting the power source here keeps
        // that block attributed to the card/relic that applied the power.
        TryPatch(harmony, typeof(SelfFormingClayPower), "AfterBlockCleared", prefix, postfix);
        TryPatch(harmony, typeof(CoolantPower), "AfterSideTurnStart", prefix, postfix);
        // Blur prevents the block clear (AfterPreventingBlockClear) and
        // decrements itself at turn start. Neither produces a contribution,
        // but the context keeps ShouldClearBlock/after-hook bookkeeping
        // consistent with the other block powers.
        TryPatch(harmony, typeof(BlurPower), "AfterPreventingBlockClear", prefix, postfix);
        TryPatch(harmony, typeof(BlurPower), "AfterSideTurnStart", prefix, postfix);
        // Barricade is applied as a power and never clears block.
        TryPatch(harmony, typeof(BarricadePower), "AfterApplied", prefix, postfix);

        // ── Healing powers ──
        TryPatch(harmony, typeof(RegenPower), "BeforeSideTurnEndEarly", prefix, postfix);

        // ── Shared / Colorless ──
        TryPatch(harmony, typeof(SmokestackPower), "AfterCardGeneratedForCombat", prefix, postfix);
        TryPatch(harmony, typeof(RollingBoulderPower), "AfterPlayerTurnStart", prefix, postfix);
        // Fix 3.5 (Round 14 v5): RollingBoulder's non-test path dispatches damage
        // through a Godot NRollingBoulderVfx signal callback (Callable.From(...)).
        // The signal handler runs in a fresh ExecutionContext, so AsyncLocal values
        // set by the AfterPlayerTurnStart prefix don't propagate to DoDamage.
        // Patching the private DoDamage method ensures the power context is
        // re-established at the actual damage dispatch site, regardless of which
        // async path reached it.
        TryPatch(harmony, typeof(RollingBoulderPower), "DoDamage", prefix, postfix);
        TryPatch(harmony, typeof(SpeedsterPower), "AfterCardDrawn", prefix, postfix);
        TryPatch(harmony, typeof(SerpentFormPower), "AfterCardPlayed", prefix, postfix);
        TryPatch(harmony, typeof(TrashToTreasurePower), "AfterCardGeneratedForCombat", prefix, postfix);
        // Stampede's auto-played cards get power context from
        // AfterAutoPostPlayPhaseEntered above, then generate their own CardPlay events.

        // Third-party powers are not known at compile time. Attach the same
        // prefix/postfix pair to every hook method declared by a mod power;
        // EnsurePatched runs at combat setup when ModelDb is populated.
        PowerHookAutoPatcher.Attach(harmony, prefix, postfix);

        // NOTE: TemporaryStrengthPower.AfterSideTurnEnd is handled by TempStrengthRevertPatch
        // with specific revert logic, not the generic Set/Clear power context.
    }

    private static void TryPatch(Harmony harmony, Type type, string methodName,
        HarmonyMethod prefix, HarmonyMethod postfix)
    {
        try
        {
            var method = AccessTools.Method(type, methodName);
            if (method == null)
            {
                Safe.Warn($"[PowerPatch] Method not found: {type.Name}.{methodName}");
                return;
            }
            harmony.Patch(method, prefix, postfix);
        }
        catch (Exception ex)
        {
            Safe.Warn($"[PowerPatch] Failed {type.Name}.{methodName}: {ex.Message}");
        }
    }
}

// ═══════════════════════════════════════════════════════════
// Module A+F: Damage/Block modifier attribution
// Patches Hook.ModifyDamageInternal and Hook.ModifyBlock to capture
// per-modifier contributions (Strength, Vulnerable, Dexterity, Frail, etc.)
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class DamageModifierPatch
{
    /// <summary>
    /// Patch Hook.ModifyDamage (the public entry point) to capture base damage before
    /// modifiers and the final result after, then record per-modifier contributions.
    /// </summary>
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
    [HarmonyPrefix]
    public static void BeforeModifyDamage(decimal damage, out decimal __state)
    {
        __state = damage;
        // Fix-3: Clear stale modifiers from previous call to prevent leaking
        ContributionMap.Instance.LastDamageModifiers.Clear();
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
    [HarmonyPostfix]
    public static void AfterModifyDamage(decimal __result, decimal __state,
        Creature? target, Creature? dealer, ValueProp props, CardModel? cardSource,
        IEnumerable<AbstractModel> modifiers)
    {
        Safe.Run(() =>
        {
            // Only track damage dealt by player to enemies
            if (dealer == null || !dealer.IsPlayer || target == null || target.IsPlayer)
                return;
            // IsPoweredAttack = has Move flag and not Unpowered
            if (!props.HasFlag(ValueProp.Move) || props.HasFlag(ValueProp.Unpowered))
                return;
            // Card/UI previews also call ModifyDamage outside a real
            // CreatureCmd.Damage. Do not let them replace the live modifier
            // list that the next real hit will consume.
            if (!RealDamageGuardPatch.IsInsideCreatureDamage)
                return;

            decimal baseDmg = __state;
            decimal finalDmg = __result;
            decimal totalBonus = finalDmg - baseDmg;

            if (totalBonus <= 0 || modifiers == null)
                return;

            var modList = ContributionMap.Instance.LastDamageModifiers;
            modList.Clear();

            // Attribute modifier bonuses to their power/relic sources
            foreach (var mod in modifiers)
            {
                if (mod is PowerModel power)
                {
                    var powerId = power.Id.Entry;
                    if (string.IsNullOrEmpty(powerId)) continue;

                    // For additive modifiers (Strength, Vigor, etc.), get the additive contribution
                    decimal additive = power.ModifyDamageAdditive(target, baseDmg, props, dealer, cardSource, null);

                    if (additive != 0)
                    {
                        // Multi-source: distribute additive bonus proportionally
                        int totalAdd = Math.Abs((int)additive);
                        var distributed = ContributionMap.Instance.DistributeByPowerSources(powerId, totalAdd);
                        foreach (var (srcId, srcType, share) in distributed)
                            modList.Add(new ContributionMap.ModifierContribution(srcId, srcType, share));
                        continue;
                    }

                    // For multiplicative modifiers
                    decimal multiplicative = power.ModifyDamageMultiplicative(target, baseDmg + additive, props, dealer, cardSource, null);
                    if (multiplicative == 1m || multiplicative <= 0) continue;

                    // Round 9 round 53: skip multiplicative modifiers < 1.
                    // This function runs on the player→enemy path only, so any
                    // `multiplicative < 1` is a debuff on the PLAYER (e.g. Weak)
                    // that REDUCES outgoing damage. Attributing the reduction as
                    // a positive damage contribution (as DecomposeWeakContribution
                    // used to) was turning enemy-applied Weak into a bogus
                    // "+2 damage" row in the contribution panel. Defensive
                    // mitigation tracking (MitigatedByDebuff) happens separately
                    // via OnWeakMitigation on the enemy→player path.
                    if (multiplicative < 1m) continue;

                    // H2-R: Decompose VulnerablePower internal modifiers into
                    // base / PaperPhrog / Cruelty / Debilitate sub-contributions.
                    if (powerId == "VULNERABLE_POWER")
                    {
                        DecomposeVulnerableContribution(power, target, dealer, props, cardSource,
                            finalDmg, multiplicative, modList);
                        continue;
                    }

                    // Standard multiplicative: contribution = finalDmg - finalDmg/multiplier
                    int contribution = (int)(finalDmg - finalDmg / multiplicative);
                    if (contribution == 0) continue;

                    // Multi-source: distribute multiplicative bonus proportionally
                    var multDistributed = ContributionMap.Instance.DistributeByPowerSources(
                        powerId, Math.Abs(contribution));
                    foreach (var (psId, psType, share) in multDistributed)
                        modList.Add(new ContributionMap.ModifierContribution(psId, psType, share));
                }
                else if (mod is RelicModel relic)
                {
                    var relicId = relic.Id.Entry;
                    if (string.IsNullOrEmpty(relicId)) continue;

                    decimal additive = relic.ModifyDamageAdditive(target, baseDmg, props, dealer, cardSource, null);
                    if (additive != 0)
                    {
                        modList.Add(new ContributionMap.ModifierContribution(
                            relicId, "relic", Math.Abs((int)additive)));
                        continue;
                    }

                    decimal multiplicative = relic.ModifyDamageMultiplicative(
                        target, baseDmg + additive, props, dealer, cardSource, null);
                    if (multiplicative != 1m && multiplicative > 0)
                    {
                        if (multiplicative < 1m) continue;
                        int contribution = (int)(finalDmg - finalDmg / multiplicative);
                        if (contribution > 0)
                            modList.Add(new ContributionMap.ModifierContribution(
                                relicId, "relic", contribution));
                    }
                }
            }
        });
    }

    /// <summary>
    /// H2-R: Decompose VulnerablePower's combined multiplier into individual contributions:
    /// Vulnerable base (1.5) + PaperPhrog (+0.25) + Cruelty (+Amount/100) + Debilitate (doubles bonus).
    /// Each sub-contributor gets a proportional share of the total Vulnerable damage bonus.
    /// </summary>
    private static void DecomposeVulnerableContribution(
        PowerModel vulnPower, Creature? target, Creature? dealer, ValueProp props, CardModel? cardSource,
        decimal finalDmg, decimal combinedMult,
        List<ContributionMap.ModifierContribution> modList)
    {
        // Total damage bonus from Vulnerable = finalDmg - finalDmg / combinedMult
        int totalContrib = (int)(finalDmg - finalDmg / combinedMult);
        if (totalContrib <= 0) return;

        // Base Vulnerable multiplier bonus (typically 0.5 from 1.5)
        decimal vulnBaseDelta = 0.5m;
        decimal phrogDelta = 0;
        decimal crueltyDelta = 0;
        decimal debilitateDelta = 0;

        // Check PaperPhrog relic on dealer
        if (dealer?.Player != null)
        {
            var phrog = dealer.Player.GetRelic<PaperPhrog>();
            if (phrog != null)
                phrogDelta = 0.25m;
        }

        // Check CrueltyPower on dealer
        if (dealer != null)
        {
            var cruelty = dealer.GetPower<CrueltyPower>();
            if (cruelty != null)
                crueltyDelta = (decimal)cruelty.Amount / 100m;
        }

        // Debilitate on target doubles the bonus
        if (target != null)
        {
            var debilitate = target.GetPower<DebilitatePower>();
            if (debilitate != null)
            {
                decimal preDebilMult = 1m + vulnBaseDelta + phrogDelta + crueltyDelta;
                debilitateDelta = preDebilMult - 1m; // doubles the bonus
            }
        }

        // Proportional share of total contribution
        decimal subTotal = vulnBaseDelta + phrogDelta + crueltyDelta + debilitateDelta;
        if (subTotal <= 0) return;

        // PRD M5 — FIFO head-source attribution for Vulnerable. Vulnerable
        // is a boolean ×1.5 multiplier (stack count only affects duration,
        // not magnitude), so the entire turn's bonus belongs to whichever
        // applier sits at the FIFO queue head. Per-turn DecrementDebuffLayers
        // ticks the head down each turn so the next source promotes when
        // the head expires.
        int vulnShare = (int)Math.Round(totalContrib * (vulnBaseDelta / subTotal));
        if (vulnShare > 0 && target != null)
        {
            var head = ContributionMap.Instance.GetDebuffHeadSource(
                target.GetHashCode(), "VULNERABLE_POWER");
            if (head != null)
            {
                modList.Add(new ContributionMap.ModifierContribution(
                    head.SourceId, head.SourceType, vulnShare));
            }
            else
            {
                modList.Add(new ContributionMap.ModifierContribution(
                    "VULNERABLE_POWER", "power", vulnShare));
            }
        }

        // PaperPhrog relic
        if (phrogDelta > 0)
        {
            int phrogShare = (int)Math.Round(totalContrib * (phrogDelta / subTotal));
            if (phrogShare > 0)
                modList.Add(new ContributionMap.ModifierContribution("PAPER_PHROG", "relic", phrogShare));
        }

        // CrueltyPower
        if (crueltyDelta > 0)
        {
            var crueltySource = ContributionMap.Instance.GetPowerSource("CRUELTY_POWER");
            int crueltyShare = (int)Math.Round(totalContrib * (crueltyDelta / subTotal));
            if (crueltyShare > 0)
                modList.Add(new ContributionMap.ModifierContribution(
                    crueltySource?.SourceId ?? "CRUELTY_POWER", crueltySource?.SourceType ?? "power", crueltyShare));
        }

        // DebilitatePower
        if (debilitateDelta > 0)
        {
            var debilSource = ContributionMap.Instance.GetPowerSource("DEBILITATE_POWER");
            int debilShare = (int)Math.Round(totalContrib * (debilitateDelta / subTotal));
            if (debilShare > 0)
                modList.Add(new ContributionMap.ModifierContribution(
                    debilSource?.SourceId ?? "DEBILITATE_POWER", debilSource?.SourceType ?? "power", debilShare));
        }
    }

    // Round 14 v5 review §11: DecomposeWeakContribution removed — dead code.
    // Replaced by BeforeModifyDamage's `if (multiplicative < 1m) continue;` gate
    // which skips Weak in the player→enemy damage path entirely. Weak's contribution
    // is now tracked exclusively as player-side MitigatedByDebuff via OnWeakMitigation.
}

// ═══════════════════════════════════════════════════════════
// C1: Enemy base damage capture (for str reduction formula)
// Captures enemy's base damage BEFORE modifiers so we can compute
// how much strength reduction actually mitigated.
// Also captures Colossus/Intangible reduction for enemy→player damage.
// ═══════════════════════════════════════════════════════════

/// <summary>
/// Async-local guard that is true only while we are inside a real
/// CreatureCmd.Damage call. Hook.ModifyDamage is also called during
/// intent-display UI updates and AI evaluation; those calls happen OUTSIDE
/// CreatureCmd.Damage and must not produce contribution entries.
/// A depth counter (not a bool) keeps nested Damage calls — e.g. Thorns or
/// Juggernaut firing while resolving another hit — inside the window.
/// AsyncLocal (not ThreadStatic) is required because Damage is async and its
/// continuation may resume on a different thread.
/// </summary>
public static class RealDamageGuardPatch
{
    private static readonly AsyncLocal<int> _damageDepth = new();

    public static bool IsInsideCreatureDamage => _damageDepth.Value > 0;

    /// <summary>
    /// v0.113 routes attacks through the 8-parameter
    /// <c>Damage(PlayerChoiceContext, IEnumerable&lt;DamageTargetData&gt;, ...)</c>
    /// root overload; v0.111 only has the 7-parameter
    /// <c>IEnumerable&lt;Creature&gt;</c> overload. Patch every overload that
    /// exists at runtime. When both a wrapper and the root are available, both
    /// are wrapped; the depth counter makes the nested window harmless.
    /// Attribute patching cannot express this fallback, so install manually.
    /// </summary>
    public static void Patch(Harmony harmony)
    {
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(RealDamageGuardPatch), nameof(BeforeDamage)));
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(RealDamageGuardPatch), nameof(AfterDamage)));

        int patched = 0;

        // v0.113 root: IEnumerable<DamageTargetData>. Resolve the element type
        // by name because it does not exist in the v0.111 assembly.
        var damageTargetDataType = AccessTools.TypeByName(
            "MegaCrit.Sts2.Core.Entities.Creatures.DamageTargetData");
        if (damageTargetDataType != null)
        {
            var root = AccessTools.Method(typeof(CreatureCmd), "Damage", new Type[]
            {
                typeof(PlayerChoiceContext),
                typeof(IEnumerable<>).MakeGenericType(damageTargetDataType),
                typeof(decimal),
                typeof(ValueProp),
                typeof(Creature),
                typeof(CardModel),
                typeof(CardPlay),
                typeof(ModifyDamageHookType),
            });
            if (root != null)
            {
                TryPatchMethod(harmony, root, prefix, postfix, "modern root (DamageTargetData)");
                patched++;
            }
        }

        // v0.111 fallback: 7-parameter IEnumerable<Creature>.
        var legacy = AccessTools.Method(typeof(CreatureCmd), "Damage", new Type[]
        {
            typeof(PlayerChoiceContext),
            typeof(IEnumerable<Creature>),
            typeof(decimal),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel),
            typeof(CardPlay),
        });
        if (legacy != null)
        {
            TryPatchMethod(harmony, legacy, prefix, postfix, "v0.111 7-param");
            patched++;
        }

        if (patched == 0)
            Safe.Warn("[RealDamageGuard] no matching CreatureCmd.Damage overload");
    }

    private static void TryPatchMethod(Harmony harmony, MethodBase target,
        HarmonyMethod prefix, HarmonyMethod postfix, string label)
    {
        try
        {
            harmony.Patch(target, prefix: prefix, postfix: postfix);
            Safe.Info($"[RealDamageGuard] patched {label} CreatureCmd.Damage");
        }
        catch (Exception ex)
        {
            Safe.Warn($"[RealDamageGuard] failed to patch {label}: {ex.Message}");
        }
    }

    private static void BeforeDamage()
        => _damageDepth.Value = _damageDepth.Value + 1;

    private static void AfterDamage()
    {
        int depth = _damageDepth.Value;
        if (depth > 0) _damageDepth.Value = depth - 1;
    }
}

[HarmonyPatch]
public static class EnemyDamageIntentPatch
{
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
    [HarmonyPrefix]
    public static void BeforeModifyDamage_Enemy(decimal damage, Creature? target, Creature? dealer,
        out decimal __state)
    {
        __state = damage;
        Safe.Run(() =>
        {
            if (dealer == null || dealer.IsPlayer) return;
            ContributionMap.Instance.PendingEnemyBaseDamage = (int)damage;
            // Dealer's current StrengthPower at hit time — already reflects
            // any reductions we've recorded (e.g. Piercing Wail's -8 has
            // already been applied before the attack fires). Used in
            // CombatTracker.OnDamageDealt to reconstruct "damage that would
            // have been dealt without our reductions" = base + (currentStr +
            // totalReduction). This matters when the enemy had positive Str
            // (e.g. buffed) before our reduction: raw base alone undercounts
            // the actual damage we prevented per hit.
            var str = dealer.GetPower<StrengthPower>();
            ContributionMap.Instance.PendingEnemyCurrentStr = (int)(str?.Amount ?? 0);
        });
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
    [HarmonyPostfix]
    public static void AfterModifyDamage_Enemy(decimal __result, decimal __state,
        Creature? target, Creature? dealer, ValueProp props, CardModel? cardSource,
        IEnumerable<AbstractModel> modifiers)
    {
        Safe.Run(() =>
        {
            // Only track enemy→player damage reduction (Intangible, Colossus,
            // generic debuffs).
            if (target == null || !target.IsPlayer) return;
            if (dealer == null || dealer.IsPlayer) return;
            // Only track damage calculated inside a real CreatureCmd.Damage
            // call. Hook.ModifyDamage is also called during intent-display
            // UI updates and AI evaluation — those recalculations fire every
            // time the player gains/loses Intangible and would accumulate
            // phantom MitigatedByBuff contributions.
            if (!RealDamageGuardPatch.IsInsideCreatureDamage) return;

            decimal baseDmg = __state;
            decimal finalDmg = __result;
            decimal reduced = baseDmg - finalDmg;
            if (reduced <= 0 || modifiers == null) return;

            foreach (var mod in modifiers)
            {
                if (mod is PowerModel power)
                {
                    var powerId = power.Id.Entry;
                    if (string.IsNullOrEmpty(powerId)) continue;

                    // Intangible: ModifyDamageCap caps damage at 1 (or 5
                    // with TheBoot). The cap is applied inside this same
                    // Hook.ModifyDamage chain, so baseDmg (the original
                    // per-hit damage entering the chain) minus finalDmg
                    // (the capped per-hit result) *is* the Intangible
                    // prevention for this hit. The PowerMitigationPatch
                    // on ModifyHpLostAfterOsty never fires for Intangible
                    // because the chain above already capped the value
                    // before it reaches that stage — so there is no
                    // double-count risk.
                    // NOTE: when other sub-1 multipliers (Weak / Colossus)
                    // are also active, their reduction is included in
                    // (baseDmg - finalDmg) as well. Those are tracked
                    // independently via OnWeakMitigation / OnColossus-
                    // Mitigation and will appear as separate rows in the
                    // defense bar. The defense total is the sum across
                    // all rows, so overcounting one row does not inflate
                    // the total.
                    if (powerId == "INTANGIBLE_POWER")
                    {
                        int prevented = (int)(baseDmg - finalDmg);
                        if (prevented > 0)
                            CombatTracker.Instance.OnIntangibleReduction((int)baseDmg, (int)finalDmg);
                    }
                    // Colossus: ModifyDamageMultiplicative with 0.5x
                    else if (powerId == "COLOSSUS_POWER")
                    {
                        int prevented = (int)(baseDmg - finalDmg);
                        if (prevented > 0)
                            CombatTracker.Instance.OnColossusMitigation(prevented, target.GetHashCode());
                    }
                    // 4.18 restoration: generic debuff-on-dealer mitigation path.
                    // For any OTHER power on the dealer with multiplier < 1 (i.e. a
                    // debuff the player applied reducing enemy outgoing damage),
                    // attribute the prevented damage back to whichever card/relic
                    // applied the debuff via the FIFO layer table.
                    //
                    // WEAK_POWER is explicitly skipped — it owns the dedicated
                    // OnWeakMitigation code path (called from AfterDamageDealt in
                    // the core module), and double-attributing it here would
                    // produce two rows in the contribution chart: one credited to
                    // the card (from OnWeakMitigation) AND one credited to the
                    // power ID itself (from this fallback). That's exactly the
                    // "眼部攻击 + weak_power 双份" bug from the 4.18 changelog.
                    else if (powerId != "WEAK_POWER")
                    {
                        if (power.Owner == null || power.Owner != dealer) continue;
                        decimal multiplicative;
                        try
                        {
                            multiplicative = power.ModifyDamageMultiplicative(
                                target, baseDmg, props, dealer, cardSource, null);
                        }
                        catch { continue; }
                        if (multiplicative <= 0m || multiplicative >= 1m) continue;

                        int prevented = (int)(baseDmg / multiplicative - baseDmg);
                        if (prevented <= 0) continue;

                        var fractions = ContributionMap.Instance.GetDebuffSourceFractions(
                            dealer.GetHashCode(), powerId);
                        if (fractions.Count > 0)
                        {
                            foreach (var (srcId, srcType, frac) in fractions)
                            {
                                int share = (int)System.Math.Round(prevented * frac);
                                if (share > 0)
                                    CombatTracker.Instance.OnDebuffPrevention(srcId, srcType, share);
                            }
                        }
                        // Intentionally no power-id fallback: if no layer is
                        // recorded we drop the attribution rather than write
                        // a row keyed by the power id (which would surface as
                        // a bare "SLOWED_POWER"/"WEAK_POWER" bar in the chart).
                    }
                }
                else if (mod is RelicModel relic)
                {
                    // Round 15: player relic that reduced incoming damage via
                    // a ModifyDamageMultiplicative override (UndyingSigil 0.5x
                    // when at low HP, etc.). Per PRD §防御归因, credit the
                    // prevented damage as MitigatedByBuff on the relic.
                    var relicId = relic.Id.Entry;
                    if (string.IsNullOrEmpty(relicId)) continue;

                    decimal multiplicative = relic.ModifyDamageMultiplicative(
                        target, baseDmg, props, dealer, cardSource, null);
                    // Only reductions (< 1m) count as defense here.
                    if (multiplicative >= 1m || multiplicative <= 0) continue;

                    // Per PRD: contribution = finalDmg * (1 - multiplicative) / multiplicative
                    // equivalent to finalDmg_pre_this_mod - finalDmg_post = baseDmg*(1-mult).
                    // Approximate with the post-all-mods finalDmg to stay conservative.
                    int prevented = (int)(finalDmg * (1m - multiplicative) / multiplicative);
                    if (prevented > 0)
                        CombatTracker.Instance.OnRelicIncomingDamageMitigation(relicId, prevented);
                }
            }
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Fix-1: Decrement FIFO debuff layers when duration ticks down
// PowerModel.SetAmount is synchronous void — safe for Harmony.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class DebuffDurationPatch
{
    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.SetAmount))]
    [HarmonyPrefix]
    public static void BeforeSetAmount(PowerModel __instance, out int __state)
    {
        __state = __instance.Amount;
    }

    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.SetAmount))]
    [HarmonyPostfix]
    public static void AfterSetAmount(PowerModel __instance, int amount, int __state)
    {
        Safe.Run(() =>
        {
            if (amount == __state) return;
            var owner = __instance.Owner;
            if (owner == null) return;

            var powerId = __instance.Id.Entry;
            if (string.IsNullOrEmpty(powerId)) return;

            int creatureHash = owner.GetHashCode();
            bool isPlayer = owner.IsPlayer;

            if (amount > __state)
            {
                // 4.18 fix: feed OnPowerApplied the DELTA, not the new total.
                // This makes every new application of a duration-based debuff
                // (Vulnerable/Poison/etc) record its own FIFO layer with the
                // duration it actually contributed, so multi-source attribution
                // splits proportionally instead of collapsing to one source.
                int delta = amount - __state;
                bool isLocalOwner = !isPlayer || CombatHistoryPatch.IsLocalCreature(owner);
                CombatTracker.Instance.OnPowerApplied(powerId, delta, creatureHash, isPlayer, isLocalOwner);
            }
            else if (!isPlayer
                && (powerId == "VULNERABLE_POWER" || powerId == "WEAK_POWER"
                    || powerId == "POISON_POWER"))
            {
                // Per-turn decrement: tick FIFO layers down by the lost
                // stacks so layers expire in application order.
                //
                // VUL/WEAK: each turn power.amount decreases by 1, the head
                // layer's Duration drops by 1, and when it hits 0 the next
                // applier promotes to the head (PRD M5 / DEF-2c).
                //
                // POISON: each turn power.amount = stacks_remaining drops
                // by 1 after the tick fires. We attribute that lost stack
                // to whichever source contributed the FIFO-head stack so
                // the per-source totals sum exactly to the enemy's total
                // poison damage (PRD I1). Without this, multi-source poison
                // would either over-attribute (no decrement, fractions
                // never converge) or under-attribute (stacks "leak").
                int decremented = __state - amount;
                for (int i = 0; i < decremented; i++)
                    ContributionMap.Instance.DecrementDebuffLayers(creatureHash, powerId);
            }
        });
    }
}

[HarmonyPatch]
public static class BlockModifierPatch
{
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyBlock))]
    [HarmonyPrefix]
    public static void BeforeModifyBlock(decimal block, out decimal __state)
    {
        __state = block;
    }

    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyBlock))]
    [HarmonyPostfix]
    public static void AfterModifyBlock(decimal __result, decimal __state,
        Creature target, ValueProp props, CardModel? cardSource, CardPlay? cardPlay,
        IEnumerable<AbstractModel> modifiers)
    {
        Safe.Run(() =>
        {
            if (target == null || !target.IsPlayer) return;
            // A hand-card block preview has no CardPlay; the real block gain
            // always carries the play context. Do not write preview modifiers
            // into the live list.
            if (cardSource != null && cardPlay == null
                && cardSource.Pile?.Type == PileType.Hand)
                return;

            decimal baseBlock = __state;
            decimal finalBlock = __result;
            decimal totalBonus = finalBlock - baseBlock;

            if (totalBonus <= 0 || modifiers == null)
                return;

            var modList = ContributionMap.Instance.LastBlockModifiers;
            modList.Clear();

            // Mirror AfterModifyDamage attribution: query each power's actual hook
            // contribution rather than reading power.Amount (which is a duration
            // counter for debuffs like Frail and produces phantom positive block).
            // Negative contributions (multiplicative < 1m, i.e. Frail/NoBlock etc.
            // reducing player block) are filtered out — they are NOT defense
            // contributions and must not appear in the defense bar.
            foreach (var mod in modifiers)
            {
                if (mod is PowerModel power)
                {
                    var powerId = power.Id.Entry;
                    if (string.IsNullOrEmpty(powerId)) continue;

                    decimal additive = power.ModifyBlockAdditive(target, baseBlock, props, cardSource, cardPlay);
                    if (additive > 0)
                    {
                        int totalAdd = (int)additive;
                        if (totalAdd <= 0) continue;
                        var distributed = ContributionMap.Instance.DistributeByPowerSources(powerId, totalAdd);
                        foreach (var (srcId, srcType, share) in distributed)
                            modList.Add(new ContributionMap.ModifierContribution(srcId, srcType, share));
                        continue;
                    }

                    decimal multiplicative = power.ModifyBlockMultiplicative(target, baseBlock + additive, props, cardSource, cardPlay);
                    if (multiplicative == 1m || multiplicative <= 0) continue;
                    // Skip multiplicative < 1m — these are player-side block debuffs
                    // (Frail 0.75x etc.) that REDUCE block. Attributing their negative
                    // delta as a positive defense contribution was the phantom-bar bug.
                    if (multiplicative < 1m) continue;

                    int contribution = (int)(finalBlock - finalBlock / multiplicative);
                    if (contribution <= 0) continue;

                    var multDistributed = ContributionMap.Instance.DistributeByPowerSources(powerId, contribution);
                    foreach (var (psId, psType, share) in multDistributed)
                        modList.Add(new ContributionMap.ModifierContribution(psId, psType, share));
                }
                else if (mod is RelicModel relic)
                {
                    // Round 15: relic that boosts block via a ModifyBlock*
                    // override (e.g. VitruvianMinion 2x on Minion cards).
                    // Mirrors the RelicModel branch in AfterModifyDamage.
                    var relicId = relic.Id.Entry;
                    if (string.IsNullOrEmpty(relicId)) continue;

                    decimal additive = relic.ModifyBlockAdditive(target, baseBlock, props, cardSource, cardPlay);
                    if (additive > 0)
                    {
                        modList.Add(new ContributionMap.ModifierContribution(
                            relicId, "relic", (int)additive));
                        continue;
                    }

                    decimal multiplicative = relic.ModifyBlockMultiplicative(
                        target, baseBlock + additive, props, cardSource, cardPlay);
                    if (multiplicative == 1m || multiplicative <= 0) continue;
                    if (multiplicative < 1m) continue;

                    int contribution = (int)(finalBlock - finalBlock / multiplicative);
                    if (contribution > 0)
                        modList.Add(new ContributionMap.ModifierContribution(
                            relicId, "relic", contribution));
                }
            }
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Module C: Energy gain tracking
// Records EnergyGained when energy actually lands in the local
// player's combat pool (PlayerCombatState.GainEnergy).
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class EnergyGainPatch
{
    // PlayerCombatState keeps its owner in a private readonly field; there is
    // no public accessor. Resolve once and read per call.
    private static readonly FieldInfo? PlayerField =
        AccessTools.Field(typeof(PlayerCombatState), "_player");

    // Record the amount that actually reached the player's energy pool.
    // PlayerCmd.GainEnergy is the request path (it runs ModifyEnergyGain and
    // async hooks before applying); patching it credited the requested value
    // even when the effect was skipped or clamped, and double-counted when
    // both the command and the state setter changed energy.
    [HarmonyPatch(typeof(PlayerCombatState), nameof(PlayerCombatState.GainEnergy))]
    [HarmonyPostfix]
    public static void AfterGainEnergy(PlayerCombatState __instance, decimal amount)
    {
        Safe.Run(() =>
        {
            if (amount <= 0) return;
            if (PlayerField?.GetValue(__instance) is not Player owner) return;
            if (!CombatHistoryPatch.IsLocalPlayer(owner)) return;
            CombatTracker.Instance.OnEnergyGained((int)amount);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Module E: Card origin tracking (generated/transformed cards)
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class CardOriginPatch
{
    /// <summary>
    /// Tracks CardCmd.Transform to record that the new card originated from
    /// the card that was being played (PrimalForce transforms attacks to GiantRock).
    /// </summary>
    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Transform), new Type[] { typeof(CardModel), typeof(CardModel), typeof(CardPreviewStyle) })]
    [HarmonyPostfix]
    public static void AfterTransform(CardModel original, CardModel replacement)
    {
        Safe.Run(() =>
        {
            if (replacement == null) return;
            var replacementId = replacement.Id.Entry;
            if (replacementId == null) return;

            // Use the auto-play root first; otherwise the currently-playing card.
            var activeAutoRoot = CombatTracker.Instance.ActiveAutoRootId;
            if (activeAutoRoot != null)
            {
                CombatTracker.Instance.RecordCardOrigin(
                    replacement.GetHashCode(), activeAutoRoot,
                    CombatTracker.Instance.ActiveAutoRootType ?? "card");
                return;
            }
            var activeCard = CombatTracker.Instance.ActiveCardId;
            var originId = activeCard ?? original?.Id.Entry ?? "unknown";
            CombatTracker.Instance.RecordCardOrigin(
                replacement.GetHashCode(), originId, "card");
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Module D: Upgrade source tracking
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class CardUpgradeTrackerPatch
{
    private static Dictionary<int, (decimal Damage, decimal Block)> _preUpgradeValues = new();

    /// <summary>
    /// Before a batch upgrade, capture pre-upgrade damage/block for every
    /// upgradable card.  We patch the IEnumerable overload because the
    /// single-card overload delegates to it — one patch covers both paths.
    /// </summary>
    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Upgrade),
        new Type[] { typeof(IEnumerable<CardModel>), typeof(CardPreviewStyle) })]
    [HarmonyPrefix]
    public static void BeforeUpgrade(IEnumerable<CardModel> cards)
    {
        Safe.Run(() =>
        {
            _preUpgradeValues.Clear();
            foreach (var card in cards)
            {
                if (!card.IsUpgradable) continue;
                var dv = card.DynamicVars;
                decimal preDamage = dv != null && dv.TryGetValue("Damage", out var dmg) ? dmg.BaseValue : 0;
                decimal preBlock = dv != null && dv.TryGetValue("Block", out var blk) ? blk.BaseValue : 0;
                _preUpgradeValues[card.GetHashCode()] = (preDamage, preBlock);
            }
        });
    }

    /// <summary>
    /// After batch upgrade, compute damage/block deltas for each card and
    /// record them with the correct upgrader source.
    /// </summary>
    [HarmonyPatch(typeof(CardCmd), nameof(CardCmd.Upgrade),
        new Type[] { typeof(IEnumerable<CardModel>), typeof(CardPreviewStyle) })]
    [HarmonyPostfix]
    public static void AfterUpgrade(IEnumerable<CardModel> cards)
    {
        if (_preUpgradeValues.Count == 0) return;
        Safe.Run(() =>
        {
            var tracker = CombatTracker.Instance;
            string sourceId;
            string sourceType;
            string? upgraderOrigin = null;
            if (tracker.ActivePowerSourceId != null)
            {
                sourceId = tracker.ActivePowerSourceId;
                sourceType = tracker.ActivePowerSourceType ?? "power";
            }
            else if (tracker.ActiveRelicId != null)
            {
                sourceId = tracker.ActiveRelicId;
                sourceType = "relic";
            }
            else if (tracker.ActivePotionId != null)
            {
                sourceId = tracker.ActivePotionId;
                sourceType = "potion";
            }
            else if (tracker.ActiveCardId != null)
            {
                sourceId = tracker.ActiveCardId;
                sourceType = "card";
                upgraderOrigin = tracker.ActiveCardOrigin;
            }
            else
            {
                sourceId = "upgrade";
                sourceType = "upgrade";
            }

            foreach (var card in cards)
            {
                int hash = card.GetHashCode();
                if (!_preUpgradeValues.TryGetValue(hash, out var pre)) continue;

                var dv = card.DynamicVars;
                decimal postDamage = dv != null && dv.TryGetValue("Damage", out var dmg) ? dmg.BaseValue : 0;
                decimal postBlock = dv != null && dv.TryGetValue("Block", out var blk) ? blk.BaseValue : 0;

                int damageDelta = (int)(postDamage - pre.Damage);
                int blockDelta = (int)(postBlock - pre.Block);

                if (damageDelta <= 0 && blockDelta <= 0) continue;

                ContributionMap.Instance.RecordUpgradeDelta(hash,
                    damageDelta, blockDelta, sourceId, sourceType, upgraderOrigin);
            }
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Stars gained tracking
// Records StarsContribution when stars actually land in the
// local player's combat pool (PlayerCombatState.GainStars).
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class StarsGainedPatch
{
    private static readonly FieldInfo? PlayerField =
        AccessTools.Field(typeof(PlayerCombatState), "_player");

    // Record stars at the point they are added to the player's pool, not at
    // the PlayerCmd request. This keeps the value identical to what the game
    // actually granted and lets us filter non-local players.
    [HarmonyPatch(typeof(PlayerCombatState), nameof(PlayerCombatState.GainStars))]
    [HarmonyPostfix]
    public static void AfterGainStars(PlayerCombatState __instance, decimal amount)
    {
        Safe.Run(() =>
        {
            if (amount <= 0) return;
            if (PlayerField?.GetValue(__instance) is not Player owner) return;
            if (!CombatHistoryPatch.IsLocalPlayer(owner)) return;
            CombatTracker.Instance.OnStarsGained((int)amount);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Existing patches: Buffer, Intangible, Potion
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class PowerMitigationPatch
{
    [HarmonyPatch(typeof(BufferPower), nameof(BufferPower.ModifyHpLostAfterOstyLate))]
    [HarmonyPrefix]
    public static void BeforeBufferModify(Creature target, decimal amount, out decimal __state)
    {
        __state = amount;
    }

    [HarmonyPatch(typeof(BufferPower), nameof(BufferPower.ModifyHpLostAfterOstyLate))]
    [HarmonyPostfix]
    public static void AfterBufferModify(decimal __result, decimal __state, Creature target)
    {
        Safe.Run(() =>
        {
            if (__state > 0 && __result == 0 && target.IsPlayer)
            {
                CombatTracker.Instance.OnBufferPrevention((int)__state);
            }
        });
    }

    [HarmonyPatch(typeof(IntangiblePower), nameof(IntangiblePower.ModifyHpLostAfterOsty))]
    [HarmonyPrefix]
    public static void BeforeIntangibleModify(Creature target, decimal amount, out decimal __state)
    {
        __state = amount;
    }

    [HarmonyPatch(typeof(IntangiblePower), nameof(IntangiblePower.ModifyHpLostAfterOsty))]
    [HarmonyPostfix]
    public static void AfterIntangibleModify(decimal __result, decimal __state, Creature target)
    {
        Safe.Run(() =>
        {
            if (__state > __result && __result >= 0 && target.IsPlayer)
            {
                CombatTracker.Instance.OnIntangibleReduction((int)__state, (int)__result);
            }
        });
    }

    // Round 14 v5 review §12: HardenedShell mitigates incoming damage via
    // ModifyHpLostBeforeOstyLate (Min(amount, shellRemaining)). Pattern mirrors
    // BufferPower — compute the absorbed delta as state->result, route to
    // MitigatedByBuff via a new helper on CombatTracker.
    [HarmonyPatch(typeof(HardenedShellPower), nameof(HardenedShellPower.ModifyHpLostBeforeOstyLate))]
    [HarmonyPrefix]
    public static void BeforeHardenedShellModify(Creature target, decimal amount, out decimal __state)
    {
        __state = amount;
    }

    [HarmonyPatch(typeof(HardenedShellPower), nameof(HardenedShellPower.ModifyHpLostBeforeOstyLate))]
    [HarmonyPostfix]
    public static void AfterHardenedShellModify(decimal __result, decimal __state, Creature target)
    {
        Safe.Run(() =>
        {
            if (__state > __result && __result >= 0 && target.IsPlayer)
            {
                int prevented = (int)(__state - __result);
                CombatTracker.Instance.OnHardenedShellMitigation(prevented);
            }
        });
    }
}

[HarmonyPatch]
public static class PotionUsedPatch
{
    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.PotionUsed))]
    [HarmonyPostfix]
    public static void AfterPotionUsed(CombatStateType combatState, PotionModel potion, Creature? target)
    {
        Safe.Run(() =>
        {
            var potionId = potion?.Id.Entry;
            if (!string.IsNullOrEmpty(potionId))
            {
                Safe.Info($"[DIAG:Potion] Used: {potionId}");
            }
            // Clear potion context here — this sync method fires AFTER OnUse() completes
            // inside the async OnUseWrapper chain (line 258 of PotionModel.cs).
            CombatTracker.Instance.ClearActivePotion();

            // Round 9 round 32: real-time UI refresh after potion use, mirroring
            // CardPlayFinished. Without this, contribution panel stayed stale until the
            // next card play.
            CombatTracker.Instance.NotifyCombatDataUpdated();
        });
    }
}

[HarmonyPatch]
public static class PotionContextPatch
{
    // Only Prefix — do NOT add a Postfix here.
    // OnUseWrapper is async: a Postfix would fire at the first await (before OnUse()),
    // clearing _activePotionId before effects execute.
    // Clearing happens in PotionUsedPatch.AfterPotionUsed (sync, fires after OnUse).
    [HarmonyPatch(typeof(PotionModel), nameof(PotionModel.OnUseWrapper))]
    [HarmonyPrefix]
    public static void BeforePotionUse(PotionModel __instance)
    {
        Safe.Run(() =>
        {
            // Multiplayer: only track potions used by the local player.
            if (!CombatHistoryPatch.IsLocalPlayer(__instance.Owner)) return;

            var potionId = __instance.Id.Entry;
            if (!string.IsNullOrEmpty(potionId))
            {
                CombatTracker.Instance.SetActivePotion(potionId);
            }
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Healing tracking
// Patches CreatureCmd.Heal to record HP healed with source attribution.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class HealingPatch
{
    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Heal),
        new Type[] { typeof(Creature), typeof(decimal), typeof(bool) })]
    [HarmonyPrefix]
    public static void BeforeHeal(Creature creature, decimal amount, out (int hash, decimal hpBefore) __state)
    {
        __state = (0, 0);
        try
        {
            if (creature != null && creature.IsPlayer
                && CombatHistoryPatch.IsLocalPlayer(creature.Player))
            {
                __state = (creature.GetHashCode(), creature.CurrentHp);
            }
        }
        catch { /* safe */ }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.Heal),
        new Type[] { typeof(Creature), typeof(decimal), typeof(bool) })]
    [HarmonyPostfix]
    public static void AfterHeal(Creature creature, (int hash, decimal hpBefore) __state)
    {
        Safe.Run(() =>
        {
            if (creature == null || !creature.IsPlayer) return;
            if (!CombatHistoryPatch.IsLocalPlayer(creature.Player)) return;
            if (__state.hash != creature.GetHashCode()) return;

            // NEW-3: Skip if this heal was triggered internally by GainMaxHp
            // (MaxHpGainPatch already recorded it as HpHealed)
            if (ContributionMap.Instance.CheckAndClearGainMaxHpFlag()) return;

            // Character creation starts at 0 HP and heals to full outside
            // combat. That setup heal is not a contribution. A heal that
            // starts from 0 HP inside a live combat is a revive and must be
            // recorded (BoneRepairKnife / revive-before-combat-end paths).
            if (__state.hpBefore <= 0 && !CombatTracker.Instance.LiveCombatInProgress) return;

            int actualHealed = (int)(creature.CurrentHp - __state.hpBefore);
            if (actualHealed <= 0)
            {
                CombatTracker.Instance.ClearRestHealBonus();
                return;
            }

            // Determine fallback source from room type when no active context exists
            string? fallbackId = null;
            string? fallbackType = null;
            var runState = creature.Player?.RunState;
            var room = runState?.CurrentRoom;
            int floor = runState?.TotalFloor ?? 0;

            if (room is RestSiteRoom)
            {
                fallbackId = "REST_SITE";
                fallbackType = "rest";
            }
            else if (room is EventRoom eventRoom)
            {
                // Use the specific event ID for per-event distinction
                var eventId = eventRoom.CanonicalEvent?.Id.Entry;
                fallbackId = !string.IsNullOrEmpty(eventId) ? eventId : "EVENT_UNKNOWN";
                fallbackType = "event";
            }
            else if (room is MerchantRoom)
            {
                fallbackId = "MERCHANT";
                fallbackType = "merchant";
            }
            else
            {
                // Between-floor recovery or other non-room healing
                fallbackId = $"FLOOR_{floor}_REGEN";
                fallbackType = "floor_regen";
            }

            CombatTracker.Instance.OnHealingReceived(actualHealed, fallbackId, fallbackType);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Killing blow damage capture
// CreatureCmd.Damage skips CombatHistory.DamageReceived when IsEnding is true
// (last primary enemy killed). Hook.AfterDamageGiven (line 265) is still called
// regardless. We manually patch it to capture the missed damage.
// Uses identity hash dedup to avoid double-counting results that DamageReceived
// already processed (for multi-target attacks where only the last target's hit
// was skipped).
// ═══════════════════════════════════════════════════════════

public static class KillingBlowPatcher
{
    // NOTE: Parameter names MUST match the compiled DLL, not the decompiled source.
    // Compiled: results (not damageResult), target (not originalTarget)
    public static void CaptureKillingBlow(
        CombatStateType combatState,
        Creature? dealer,
        DamageResult results,
        Creature target,
        CardModel? cardSource)
    {
        Safe.Run(() =>
        {
            // Skip if DamageReceived already handled this result
            int resultId = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(results);
            if (CombatTracker.Instance.IsDamageResultProcessed(resultId)) return;

            var receiver = results.Receiver;
            bool isPlayerReceiver = receiver.IsPlayer;

            // Only care about damage TO enemies
            if (isPlayerReceiver) return;
            if (results.TotalDamage <= 0) return;

            // Enemy self-damage and enemy-vs-enemy damage are not player
            // contribution; keep them out of the killing-blow fallback too.
            if (dealer != null && dealer.Side == CombatSide.Enemy) return;

            // Multiplayer: ignore damage caused by another player's actions.
            if (dealer != null && dealer.IsPlayer && !CombatHistoryPatch.IsLocalCreature(dealer)) return;
            if (cardSource?.Owner != null && !CombatHistoryPatch.IsLocalPlayer(cardSource.Owner)) return;

            var cardSourceId = cardSource?.Id.Entry;

            Safe.Info($"[KillingBlow] Capturing missed damage: {cardSourceId ?? "?"} → {results.TotalDamage} to {target}");

            // Invincible-phase guard — same reasoning as AfterDamageReceived.
            bool invincible = receiver.HpDisplay.IsInfinite();

            CombatTracker.Instance.OnDamageDealt(
                results.TotalDamage,
                results.BlockedDamage,
                cardSourceId,
                isPlayerReceiver,
                receiver.GetHashCode(),
                dealer?.GetHashCode() ?? 0,
                skipEnemyDamageAttribution: invincible);
        });
    }

    public static void PatchAll(Harmony harmony)
    {
        try
        {
            var targetMethod = AccessTools.Method(typeof(Hook), nameof(Hook.AfterDamageGiven));
            if (targetMethod == null)
            {
                Safe.Warn("[KillingBlow] Hook.AfterDamageGiven method not found!");
                return;
            }
            var prefix = new HarmonyMethod(AccessTools.Method(typeof(KillingBlowPatcher), nameof(CaptureKillingBlow)));
            harmony.Patch(targetMethod, prefix: prefix);
            Safe.Info("[KillingBlow] Successfully patched Hook.AfterDamageGiven");
        }
        catch (Exception ex)
        {
            Safe.Warn($"[KillingBlow] Failed to patch: {ex}");
        }
    }
}

// NOTE: RegentPowerHookContextPatch removed — consolidated into PowerHookContextPatcher.

// ═══════════════════════════════════════════════════════════
// ═══════════════════════════════════════════════════════════
// Forge tracking: records each ForgeCmd.Forge call with its source
// so SovereignBlade sub-bars can show per-source forge breakdown.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class ForgeCmdPatch
{
    [HarmonyPatch(typeof(ForgeCmd), nameof(ForgeCmd.Forge))]
    [HarmonyPostfix]
    public static void AfterForge(decimal amount, AbstractModel? source)
    {
        Safe.Run(() =>
        {
            if (amount <= 0 || source == null) return;
            string sourceId = source.Id.Entry;
            if (string.IsNullOrEmpty(sourceId)) return;
            // P2-2: Distinguish PowerModel forges from card/relic forges so
            // FlushForgeSubBars can normalize FurnacePower/BulwarkPower IDs.
            string sourceType;
            if (source is RelicModel) sourceType = "relic";
            else if (source is PowerModel) sourceType = "power";
            else sourceType = "card";
            CombatTracker.Instance.OnForge(sourceId, sourceType, (int)amount);
        });
    }
}

// SovereignBlade + SeekingEdge damage split
// When SeekingEdge is active, records the primary target (highest HP enemy)
// so that non-primary damage is attributed to SeekingEdge's source card.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class SovereignBladeSeekingEdgePatch
{
    [HarmonyPatch(typeof(SovereignBlade), "OnPlay")]
    [HarmonyPrefix]
    public static void BeforeSovereignBlade(SovereignBlade __instance)
    {
        Safe.Run(() =>
        {
            // Flush forge contributions as sub-bars under SOVEREIGN_BLADE
            CombatTracker.Instance.FlushForgeSubBars();

            if (!__instance.Owner.Creature.HasPower<SeekingEdgePower>()) return;
            var enemies = __instance.CombatState?.HittableEnemies;
            if (enemies == null || enemies.Count == 0) return;

            Creature? primary = null;
            decimal maxHp = -1;
            foreach (var e in enemies)
            {
                if (e.CurrentHp > maxHp)
                {
                    maxHp = e.CurrentHp;
                    primary = e;
                }
            }
            if (primary != null)
                CombatTracker.Instance.SetSeekingEdgeContext(primary.GetHashCode());
        });
    }

    [HarmonyPatch(typeof(SovereignBlade), "OnPlay")]
    [HarmonyPostfix]
    public static void AfterSovereignBlade()
    {
        Safe.Run(() => CombatTracker.Instance.ClearSeekingEdgeContext());
    }
}

// ═══════════════════════════════════════════════════════════
// NEW-1/NEW-2: Cost Reduction Source Tagging
// Layer 1: Records WHICH source reduced a card's cost (tag only, no amounts).
// Layer 2: CardPlayStarted postfix computes actual savings at play time.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class CostReductionSourceTagPatch
{
    // ── Generic helpers ──

    private static void TagPowerReduction(bool result, AbstractModel instance, CardModel card,
        decimal originalCost, decimal modifiedCost)
    {
        if (!result || originalCost <= modifiedCost) return;
        var powerId = instance.Id.Entry;
        var source = ContributionMap.Instance.GetPowerSource(powerId);
        string srcId = source?.SourceId ?? powerId;
        string srcType = source?.SourceType ?? "power";
        ContributionMap.Instance.TagCostReductionSource(card.GetHashCode(), srcId, srcType);
    }

    private static void TagRelicReduction(bool result, AbstractModel instance, CardModel card,
        decimal originalCost, decimal modifiedCost)
    {
        if (!result || originalCost <= modifiedCost) return;
        ContributionMap.Instance.TagCostReductionSource(
            card.GetHashCode(), instance.Id.Entry, "relic");
    }

    // ── Hook-based energy reduction tagging ──

    // VoidForm energy reduction is handled by VoidFormEnergyCostPatch with
    // a fallback target lookup. Keep star-cost tagging here.

    [HarmonyPatch(typeof(FreeAttackPower), nameof(FreeAttackPower.TryModifyEnergyCostInCombatLate))]
    [HarmonyPostfix]
    public static void AfterFreeAttackEnergy(bool __result, FreeAttackPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    [HarmonyPatch(typeof(FreeSkillPower), nameof(FreeSkillPower.TryModifyEnergyCostInCombatLate))]
    [HarmonyPostfix]
    public static void AfterFreeSkillEnergy(bool __result, FreeSkillPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    [HarmonyPatch(typeof(FreePowerPower), nameof(FreePowerPower.TryModifyEnergyCostInCombatLate))]
    [HarmonyPostfix]
    public static void AfterFreePowerEnergy(bool __result, FreePowerPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    [HarmonyPatch(typeof(CorruptionPower), nameof(CorruptionPower.TryModifyEnergyCostInCombatLate))]
    [HarmonyPostfix]
    public static void AfterCorruptionEnergy(bool __result, CorruptionPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    [HarmonyPatch(typeof(VeilpiercerPower), nameof(VeilpiercerPower.TryModifyEnergyCostInCombatLate))]
    [HarmonyPostfix]
    public static void AfterVeilpiercerEnergy(bool __result, VeilpiercerPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    [HarmonyPatch(typeof(CuriousPower), nameof(CuriousPower.TryModifyEnergyCostInCombat))]
    [HarmonyPostfix]
    public static void AfterCuriousEnergy(bool __result, CuriousPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }

    // ── Hook-based star reduction tagging ──

    [HarmonyPatch(typeof(VoidFormPower), nameof(VoidFormPower.TryModifyStarCost))]
    [HarmonyPostfix]
    public static void AfterVoidFormStar(bool __result, VoidFormPower __instance,
        CardModel card, decimal originalCost, decimal modifiedCost)
    {
        Safe.Run(() => TagPowerReduction(__result, __instance, card, originalCost, modifiedCost));
    }
}

// ═══════════════════════════════════════════════════════════
// NEW-1: Local cost modifier source tagging
// Patches SetToFreeThisTurn, SetToFreeThisCombat to record which source
// made a card free via local modifiers (BulletTime, potions, relics, etc.)
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class LocalCostModifierSourceTagPatch
{
    [HarmonyPatch(typeof(CardModel), nameof(CardModel.SetToFreeThisTurn))]
    [HarmonyPrefix]
    public static void BeforeSetFreeThisTurn(CardModel __instance)
    {
        Safe.Run(() => TagLocalCostReduction(__instance));
    }

    [HarmonyPatch(typeof(CardModel), nameof(CardModel.SetToFreeThisCombat))]
    [HarmonyPrefix]
    public static void BeforeSetFreeThisCombat(CardModel __instance)
    {
        Safe.Run(() => TagLocalCostReduction(__instance));
    }

    private static void TagLocalCostReduction(CardModel card)
    {
        int baseCost = card.EnergyCost.Canonical;
        if (baseCost <= 0) return; // already free by default

        var tracker = CombatTracker.Instance;

        string sourceId;
        string sourceType;

        // Fix 3.6: power > relic > potion > card priority. Auto root wins.
        if (tracker.ActiveAutoRootId != null)
        {
            sourceId = tracker.ActiveAutoRootId;
            sourceType = tracker.ActiveAutoRootType ?? "card";
        }
        else if (tracker.ActivePowerSourceId != null)
        {
            sourceId = tracker.ActivePowerSourceId;
            sourceType = tracker.ActivePowerSourceType ?? "power";
        }
        else if (tracker.ActiveRelicId != null)
        {
            sourceId = tracker.ActiveRelicId;
            sourceType = "relic";
        }
        else if (tracker.ActivePotionId != null)
        {
            sourceId = tracker.ActivePotionId;
            sourceType = "potion";
        }
        else if (tracker.ActiveCardId != null)
        {
            sourceId = tracker.ActiveCardId;
            sourceType = "card";
        }
        else
        {
            return; // no context — can't attribute
        }

        // Exception rule: if source ALSO generated this card, mark as generated-and-free
        // (e.g., Attack Potion generates a card AND makes it free — only sub-bar, no energy credit)
        var origin = ContributionMap.Instance.GetCardOrigin(card.GetHashCode());
        if (origin != null && origin.Value.originId == sourceId)
        {
            ContributionMap.Instance.MarkCardAsGeneratedAndFree(card.GetHashCode());
            return;
        }

        ContributionMap.Instance.TagCostReductionSource(
            card.GetHashCode(), sourceId, sourceType);
    }
}

// ═══════════════════════════════════════════════════════════
// PRD-04 §4.2 — Confused/SneckoEye energy contribution (negative-allowed).
// ConfusedPower.AfterCardDrawn → SetThisCombat → randomized cost.
// We tag the card with the upstream Snecko source so AttributeCostSavings
// credits the energy delta (which can be negative) at play time.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class ConfusedSourceTagPatch
{
    [HarmonyPatch(typeof(ConfusedPower), nameof(ConfusedPower.AfterCardDrawn))]
    [HarmonyPostfix]
    public static void AfterConfusedRandomizesCost(
        ConfusedPower __instance, CardModel card)
    {
        Safe.Run(() =>
        {
            if (card == null || card.Owner != __instance.Owner.Player) return;
            if (card.EnergyCost.Canonical < 0) return;

            // Identify the relic that gave the player Confused.
            // Order matters: check FakeSneckoEye first (more specific), then SneckoEye.
            string sourceId;
            try
            {
                var player = __instance.Owner.Player;
                if (player == null) return;
                if (player.GetRelic<FakeSneckoEye>() != null)      sourceId = "FAKE_SNECKO_EYE";
                else if (player.GetRelic<SneckoEye>() != null)     sourceId = "SNECKO_EYE";
                else return; // Confused from some other source — skip
            }
            catch (System.Exception ex)
            {
                Safe.Warn($"ConfusedSourceTagPatch: relic lookup failed: {ex.Message}");
                return;
            }

            ContributionMap.Instance.TagCostReductionSource(
                card.GetHashCode(), sourceId, "relic");
        });
    }
}

// ═══════════════════════════════════════════════════════════
// PRD-04 §4.2 (SneckoOil) — local-cost modifier path that bypasses
// CardModel.SetToFreeThis*. SneckoOil iterates each hand card and calls
// CardEnergyCost.SetThisTurnOrUntilPlayed directly, so we hook the
// underlying setter and pick up the active potion / relic context.
// PRD-04 §4.3 (Enlightenment partial cost reduction) — Enlightenment
// rewrites every hand card to cost 1 via SetThisTurnOrUntilPlayed; this
// patch credits the delta when the card is later played.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class EnergyCostSetterTagPatch
{
    [HarmonyPatch(typeof(CardEnergyCost), nameof(CardEnergyCost.SetThisTurnOrUntilPlayed))]
    [HarmonyPostfix]
    public static void AfterSetThisTurnOrUntilPlayed(CardEnergyCost __instance)
    {
        Safe.Run(() => TagFromActiveContext(__instance));
    }

    [HarmonyPatch(typeof(CardEnergyCost), nameof(CardEnergyCost.SetThisCombat))]
    [HarmonyPostfix]
    public static void AfterSetThisCombat(CardEnergyCost __instance)
    {
        Safe.Run(() => TagFromActiveContext(__instance));
    }

    private static void TagFromActiveContext(CardEnergyCost energyCost)
    {
        // Read the private CardEnergyCost._card field via Traverse
        CardModel? card;
        try
        {
            card = Traverse.Create(energyCost).Field("_card").GetValue<CardModel>();
        }
        catch
        {
            return;
        }
        if (card == null || card.EnergyCost.Canonical < 0) return;

        // If something already tagged this card (e.g. ConfusedSourceTagPatch),
        // don't overwrite — first tagger wins for the same card hash.
        var existing = ContributionMap.Instance.GetCostReductionSourceTag(card.GetHashCode());
        if (existing != null) return;

        // Fix 3.6: power > relic > potion > card priority
        var tracker = CombatTracker.Instance;
        string sourceId;
        string sourceType;
        if (tracker.ActiveAutoRootId != null) { sourceId = tracker.ActiveAutoRootId; sourceType = tracker.ActiveAutoRootType ?? "card"; }
        else if (tracker.ActivePowerSourceId != null) { sourceId = tracker.ActivePowerSourceId; sourceType = tracker.ActivePowerSourceType ?? "power"; }
        else if (tracker.ActiveRelicId != null) { sourceId = tracker.ActiveRelicId; sourceType = "relic"; }
        else if (tracker.ActivePotionId != null) { sourceId = tracker.ActivePotionId; sourceType = "potion"; }
        else if (tracker.ActiveCardId != null) { sourceId = tracker.ActiveCardId; sourceType = "card"; }
        else return;

        // Generate-and-free exception (same as LocalCostModifierSourceTagPatch).
        var origin = ContributionMap.Instance.GetCardOrigin(card.GetHashCode());
        if (origin != null && origin.Value.originId == sourceId)
        {
            ContributionMap.Instance.MarkCardAsGeneratedAndFree(card.GetHashCode());
            return;
        }

        ContributionMap.Instance.TagCostReductionSource(
            card.GetHashCode(), sourceId, sourceType);
    }
}

// ═══════════════════════════════════════════════════════════
// Max HP Gain
// GainMaxHp increases are recorded as HpHealed (actual heal) and
// MaxHpGained (actual max-HP delta). The context flag suppresses the
// internal Heal call so HpHealed is not counted twice.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class MaxHpGainPatch
{
    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.GainMaxHp),
        new Type[] { typeof(Creature), typeof(decimal) })]
    [HarmonyPrefix]
    public static void BeforeGainMaxHp(Creature creature, decimal amount, out int __state)
    {
        __state = 0;
        try
        {
            if (creature != null && creature.IsPlayer && amount > 0m
                && CombatHistoryPatch.IsLocalPlayer(creature.Player))
            {
                __state = creature.MaxHp;
                // Flag tells HealingPatch to skip the internal Heal from GainMaxHp
                ContributionMap.Instance.SetGainMaxHpFlag(true);
            }
        }
        catch { /* safe */ }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.GainMaxHp),
        new Type[] { typeof(Creature), typeof(decimal) })]
    [HarmonyPostfix]
    public static void AfterGainMaxHp(Creature creature, int __state)
    {
        Safe.Run(() =>
        {
            if (creature == null || !creature.IsPlayer || __state == 0) return;
            if (!CombatHistoryPatch.IsLocalPlayer(creature.Player)) return;

            int actualGain = creature.MaxHp - __state;
            if (actualGain <= 0)
            {
                ContributionMap.Instance.SetGainMaxHpFlag(false);
                return;
            }
            // Note: do NOT clear the flag here — it must stay set until
            // HealingPatch sees and clears it (GainMaxHp calls Heal AFTER this Postfix)

            // Determine source context
            string? fallbackId = null;
            string? fallbackType = null;

            var tracker = CombatTracker.Instance;
            if (tracker.ActiveRelicId != null)
            {
                fallbackId = tracker.ActiveRelicId;
                fallbackType = "relic";
            }
            else if (tracker.ActiveCardId != null)
            {
                fallbackId = tracker.ActiveCardId;
                fallbackType = "card";
            }
            else if (tracker.ActivePotionId != null)
            {
                fallbackId = tracker.ActivePotionId;
                fallbackType = "potion";
            }
            else
            {
                var room = creature.Player?.RunState?.CurrentRoom;
                if (room is EventRoom eventRoom)
                {
                    // Keep per-event distinction instead of collapsing every
                    // event max-HP gain into a single EVENT row.
                    var eventId = eventRoom.CanonicalEvent?.Id.Entry;
                    fallbackId = !string.IsNullOrEmpty(eventId) ? eventId : "EVENT_UNKNOWN";
                    fallbackType = "event";
                }
                else if (room is RestSiteRoom)
                {
                    fallbackId = "REST_SITE";
                    fallbackType = "rest";
                }
                else if (room is MerchantRoom)
                {
                    fallbackId = "MERCHANT";
                    fallbackType = "merchant";
                }
            }

            // MaxHp gain also heals. Keep the actual heal in HpHealed and
            // record the max-HP delta separately; these are two metrics.
            CombatTracker.Instance.OnHealingReceived(actualGain, fallbackId, fallbackType);
            CombatTracker.Instance.OnMaxHpChanged(actualGain, fallbackId, fallbackType);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Max HP loss tracking
// Patches the shared CreatureCmd.SetMaxHp exit so one implementation works
// on v0.111.1 (LoseMaxHp(..., bool)) and v0.115.0 (LoseMaxHp(..., CardModel?)).
// Only negative actual deltas are recorded; initial max-HP creation and
// GainMaxHp are positive and are ignored here.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class MaxHpLossPatch
{
    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.SetMaxHp),
        new Type[] { typeof(Creature), typeof(decimal) })]
    [HarmonyPrefix]
    public static void BeforeSetMaxHp(Creature creature, out int __state)
    {
        __state = 0;
        try
        {
            if (creature != null && creature.IsPlayer
                && CombatHistoryPatch.IsLocalPlayer(creature.Player))
            {
                __state = creature.MaxHp;
            }
        }
        catch { /* safe */ }
    }

    [HarmonyPatch(typeof(CreatureCmd), nameof(CreatureCmd.SetMaxHp),
        new Type[] { typeof(Creature), typeof(decimal) })]
    [HarmonyPostfix]
    public static void AfterSetMaxHp(Creature creature, int __state)
    {
        Safe.Run(() =>
        {
            if (creature == null || !creature.IsPlayer || __state <= 0) return;
            if (!CombatHistoryPatch.IsLocalPlayer(creature.Player)) return;

            int delta = creature.MaxHp - __state;
            if (delta >= 0) return;

            string? fallbackId = null;
            string? fallbackType = null;
            var room = creature.Player?.RunState?.CurrentRoom;
            if (room is EventRoom eventRoom)
            {
                var eventId = eventRoom.CanonicalEvent?.Id.Entry;
                fallbackId = !string.IsNullOrEmpty(eventId) ? eventId : "EVENT_UNKNOWN";
                fallbackType = "event";
            }
            else if (room is RestSiteRoom)
            {
                fallbackId = "REST_SITE";
                fallbackType = "rest";
            }
            CombatTracker.Instance.OnMaxHpChanged(delta, fallbackId, fallbackType);
        });
    }
}

// ═══════════════════════════════════════════════════════════
// PaperCutsPower: enemy attack causes MaxHp loss through LoseMaxHp.
// Set a power context around the hook so the loss is attributed to
// 「纸伤难愈」 instead of the attacking card or UNTRACKED.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class PaperCutsMaxHpContextPatch
{
    [HarmonyPatch(typeof(PaperCutsPower), nameof(PaperCutsPower.AfterDamageGiven))]
    [HarmonyPrefix]
    public static void BeforePaperCuts(out CombatTracker.AttributionContext __state)
    {
        __state = CombatTracker.Instance.CaptureAttributionContext();
        Safe.Run(() => CombatTracker.Instance.SetActivePowerSourceManual(
            "PAPER_CUTS_POWER", "PAPER_CUTS_POWER", "power"));
    }

    [HarmonyPatch(typeof(PaperCutsPower), nameof(PaperCutsPower.AfterDamageGiven))]
    [HarmonyPostfix]
    public static void AfterPaperCuts(CombatTracker.AttributionContext __state)
    {
        Safe.Run(() => CombatTracker.Instance.RestoreAttributionContext(__state));
    }
}

// ═══════════════════════════════════════════════════════════
// NightTerrors / Terminal: modifier-driven MaxHp loss.
// These hooks call LoseMaxHp outside a relic/card context. Set a modifier
// context so the loss is not misattributed to the rest site or room.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class ModifierMaxHpContextPatch
{
    private static void SetModifierContext(ModifierModel modifier,
        out CombatTracker.AttributionContext state)
    {
        state = CombatTracker.Instance.CaptureAttributionContext();
        Safe.Run(() =>
        {
            var id = modifier.Id.Entry;
            if (!string.IsNullOrEmpty(id))
                CombatTracker.Instance.SetActivePowerSourceManual(id, id, "modifier");
        });
    }

    [HarmonyPatch(typeof(NightTerrors), nameof(NightTerrors.AfterRestSiteHeal))]
    [HarmonyPrefix]
    public static void BeforeNightTerrors(NightTerrors __instance,
        out CombatTracker.AttributionContext __state)
        => SetModifierContext(__instance, out __state);

    [HarmonyPatch(typeof(NightTerrors), nameof(NightTerrors.AfterRestSiteHeal))]
    [HarmonyPostfix]
    public static void AfterNightTerrors(CombatTracker.AttributionContext __state)
        => Safe.Run(() => CombatTracker.Instance.RestoreAttributionContext(__state));

    [HarmonyPatch(typeof(Terminal), nameof(Terminal.AfterRoomEntered))]
    [HarmonyPrefix]
    public static void BeforeTerminal(Terminal __instance,
        out CombatTracker.AttributionContext __state)
        => SetModifierContext(__instance, out __state);

    [HarmonyPatch(typeof(Terminal), nameof(Terminal.AfterRoomEntered))]
    [HarmonyPostfix]
    public static void AfterTerminal(CombatTracker.AttributionContext __state)
        => Safe.Run(() => CombatTracker.Instance.RestoreAttributionContext(__state));
}

// NEW-3 heal suppression is handled directly in AfterHeal (HealingPatch) above,
// using ContributionMap.CheckAndClearGainMaxHpFlag().

// ═══════════════════════════════════════════════════════════
// PaleBlueDot source capture
// PaleBlueDotPower.AfterCardPlayed waits 0.5 s before applying
// DrawCardsNextTurnPower. The generic power-context patch cannot be used
// here because it also installs a pending card-draw source; PaleBlueDot
// applies a power, not a draw. This narrow prefix sets only the power
// source; AsyncLocal keeps it alive across the await.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class PaleBlueDotPowerContextPatch
{
    private static readonly FieldInfo? InternalDataField =
        typeof(PowerModel).GetField("_internalData", BindingFlags.Instance | BindingFlags.NonPublic);
    private static readonly FieldInfo? ActivatedField =
        typeof(PaleBlueDotPower).GetNestedType("Data", BindingFlags.NonPublic)
            ?.GetField("alreadyActivatedThisTurn", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

    private static bool AlreadyActivated(PaleBlueDotPower power)
    {
        try
        {
            var data = InternalDataField?.GetValue(power);
            return data != null && ActivatedField?.GetValue(data) is true;
        }
        catch { return false; }
    }

    [HarmonyPatch(typeof(PaleBlueDotPower), nameof(PaleBlueDotPower.AfterCardPlayed))]
    [HarmonyPrefix]
    public static void BeforeAfterCardPlayed(PaleBlueDotPower __instance)
    {
        Safe.Run(() =>
        {
            // DisplayAmount is 0 once five card plays have happened. The
            // private per-turn flag prevents 6th+ plays from leaving a stale
            // marker after this turn's trigger has already fired.
            if (AlreadyActivated(__instance) || __instance.DisplayAmount > 0) return;

            var powerId = __instance.Id.Entry;
            if (string.IsNullOrEmpty(powerId)) return;
            var source = ContributionMap.Instance.GetPowerSource(powerId);
            CombatTracker.Instance.SetPendingPowerSource(
                "DRAW_CARDS_NEXT_TURN_POWER",
                source?.SourceId ?? "PALE_BLUE_DOT",
                source?.SourceType ?? "card");
        });
    }
}

// ═══════════════════════════════════════════════════════════
// ModifyHandDraw extra draw tracking (PaleBlueDot, Tyranny)
// Records extra draws from powers that modify hand draw count.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class HandDrawBonusPatch
{
    [HarmonyPatch(typeof(TyrannyPower), nameof(TyrannyPower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterTyrannyDraw(decimal __result, TyrannyPower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    [HarmonyPatch(typeof(DemesnePower), nameof(DemesnePower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterDemesneDraw(decimal __result, DemesnePower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    // Fix 3.4 v2 (Round 14 v5): Demesne/Friendship's ModifyMaxEnergy is a
    // PROPERTY GETTER (PlayerCombatState.MaxEnergy => Hook.ModifyMaxEnergy(...)),
    // which fires on EVERY read — UI refresh, card cost check, AI decision, etc.
    // Postfixing ModifyMaxEnergy inflated EnergyGained by a large multiplier
    // (once per read, not once per turn).
    //
    // Correct attribution point: Hook.AfterEnergyReset, which fires exactly
    // once per player turn after energy is reset. Iterate player's powers,
    // find each one that contributes to MaxEnergy, and credit its source card
    // by its Amount. Centralized so adding new energy-bonus powers is trivial.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterEnergyReset))]
    [HarmonyPostfix]
    public static void AfterEnergyResetAttribution(CombatStateType combatState, Player player)
    {
        Safe.Run(() =>
        {
            if (player?.Creature == null) return;
            foreach (var power in player.Creature.Powers)
            {
                int bonus = 0;
                string? powerId = null;
                if (power is DemesnePower demesne)
                {
                    bonus = (int)demesne.Amount;
                    powerId = demesne.Id.Entry;
                }
                else if (power is FriendshipPower friendship)
                {
                    bonus = (int)friendship.Amount;
                    powerId = friendship.Id.Entry;
                }
                else if (power is PyrePower pyre)
                {
                    // Round 14 v5 review §5: Pyre is a Regent modifier-only
                    // power (ModifyMaxEnergy override) like Demesne/Friendship.
                    // Without this branch, its energy contribution is lost.
                    bonus = (int)pyre.Amount;
                    powerId = pyre.Id.Entry;
                }
                if (bonus <= 0 || powerId == null) continue;

                var source = ContributionMap.Instance.GetPowerSource(powerId);
                if (source != null)
                    CombatTracker.Instance.AddEnergyBonusDirect(source.SourceId, source.SourceType, bonus);
                else
                    // Fallback when no source mapping exists (e.g., power applied outside
                    // tracked play): credit under the power's own ID.
                    CombatTracker.Instance.AddEnergyBonusDirect(powerId, "power", bonus);
            }

            // Round 15: relics with ModifyMaxEnergy override (SOZU, ECTOPLASM,
            // PRISMATIC_GEM, SPIKED_GAUNTLETS, WHISPERING_EARRING,
            // BLOOD_SOAKED_ROSE, PUMPKIN_CANDLE). Call the virtual
            // ModifyMaxEnergy(player, 0) — relics that override it return
            // (0 + bonus) = bonus; the default base implementation just
            // returns amount (0). This lets us pick up any current or future
            // relic that adds to max energy without a hardcoded list, and
            // also correctly respects PumpkinCandle's act-guard (it returns 0
            // when on the wrong act).
            foreach (var relic in player.Relics)
            {
                if (relic == null) continue;
                int relicBonus;
                try { relicBonus = (int)relic.ModifyMaxEnergy(player, 0m); }
                catch { continue; }
                if (relicBonus <= 0) continue;

                var relicId = relic.Id.Entry;
                if (string.IsNullOrEmpty(relicId)) continue;
                CombatTracker.Instance.AddEnergyBonusDirect(relicId, "relic", relicBonus);
            }
        });
    }

    [HarmonyPatch(typeof(MachineLearningPower), nameof(MachineLearningPower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterMachineLearningDraw(decimal __result, MachineLearningPower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    [HarmonyPatch(typeof(ToolsOfTheTradePower), nameof(ToolsOfTheTradePower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterToolsOfTheTradeDraw(decimal __result, ToolsOfTheTradePower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    [HarmonyPatch(typeof(DrawCardsNextTurnPower), nameof(DrawCardsNextTurnPower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterDrawCardsNextTurnDraw(decimal __result, DrawCardsNextTurnPower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    [HarmonyPatch(typeof(ClarityPower), nameof(ClarityPower.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterClarityDraw(decimal __result, ClarityPower __instance,
        Player player, decimal count)
    {
        Safe.Run(() =>
        {
            if (player != __instance.Owner.Player) return;
            int extra = (int)(__result - count);
            if (extra <= 0) return;
            var source = ContributionMap.Instance.GetPowerSource(__instance.Id.Entry);
            if (source != null)
                ContributionMap.Instance.RecordHandDrawBonus(source.SourceId, source.SourceType, extra);
        });
    }

    // Start the actual hand-draw window after hand draw modifiers complete.
    // Bonuses are consumed by OnCardDrawn(true) for cards beyond the base 5.
    [HarmonyPatch(typeof(Hook), nameof(Hook.AfterModifyingHandDraw))]
    [HarmonyPostfix]
    public static void AfterModifyingHandDraw()
    {
        Safe.Run(() => CombatTracker.Instance.BeginHandDrawAttribution());
    }
}

// ═══════════════════════════════════════════════════════════
// Relic ModifyHandDraw extra draw tracking
// Records extra draws from relics that modify hand draw count.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class RelicHandDrawBonusPatch
{
    private static void RecordRelicDrawBonus(RelicModel relic, decimal result, decimal count)
    {
        Safe.Run(() =>
        {
            int extra = (int)(result - count);
            if (extra <= 0) return;
            var relicId = relic.Id.Entry;
            if (!string.IsNullOrEmpty(relicId))
                ContributionMap.Instance.RecordHandDrawBonus(relicId, "relic", extra);
        });
    }

    [HarmonyPatch(typeof(BagOfPreparation), nameof(BagOfPreparation.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterBagOfPreparation(decimal __result, BagOfPreparation __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(Pocketwatch), nameof(Pocketwatch.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterPocketwatch(decimal __result, Pocketwatch __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(PaelsBlood), nameof(PaelsBlood.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterPaelsBlood(decimal __result, PaelsBlood __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(RingOfTheSnake), nameof(RingOfTheSnake.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterRingOfTheSnake(decimal __result, RingOfTheSnake __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(RingOfTheDrake), nameof(RingOfTheDrake.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterRingOfTheDrake(decimal __result, RingOfTheDrake __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(SneckoEye), nameof(SneckoEye.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterSneckoEye(decimal __result, SneckoEye __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    // ── Round 15: remaining relic draw modifiers (relics.md sweep) ──

    [HarmonyPatch(typeof(BoomingConch), nameof(BoomingConch.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterBoomingConch(decimal __result, BoomingConch __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }

    [HarmonyPatch(typeof(BigMushroom), nameof(BigMushroom.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterBigMushroom(decimal __result, BigMushroom __instance,
        Player player, decimal cardsToDraw)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, cardsToDraw);
    }

    [HarmonyPatch(typeof(PollinousCore), nameof(PollinousCore.ModifyHandDraw))]
    [HarmonyPostfix]
    public static void AfterPollinousCore(decimal __result, PollinousCore __instance,
        Player player, decimal count)
    {
        if (player == __instance.Owner) RecordRelicDrawBonus(__instance, __result, count);
    }
}

// ═══════════════════════════════════════════════════════════
// Enemy strength reduction tracking for defense attribution
// Detects when negative Strength is applied to enemies by player sources.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class EnemyStrReductionPatch
{
    // Tracks old Amount at SetAmount entry so we can compute the true delta in
    // the postfix. Moving from `ApplyInternal` postfix to `SetAmount` prefix/
    // postfix fixes three prior bugs:
    //   A. Old code used `|__instance.Amount|` (total) instead of the delta.
    //      For enemies with pre-existing Strength (e.g. boss with innate buff),
    //      Piercing Wail's -8 delta was recorded as `|new total|` which was
    //      wrong (could be smaller or larger than the actual reduction).
    //   B. ApplyInternal only fires for the FIRST power instance. Subsequent
    //      applies to the same non-instanced power go through
    //      PowerCmd.ModifyAmount, which does NOT call ApplyInternal —
    //      reductions to enemies that already had a StrengthPower were
    //      silently missed. SetAmount fires on both paths.
    //   C. TemporaryStrengthPower's "isTemporary" flag was set from the
    //      `__instance is TemporaryStrengthPower` check. But the actual silent
    //      StrengthPower apply is on a *StrengthPower* (not its TempStr
    //      wrapper), so the check always returned false and revert-on-turn-end
    //      never matched.  Fix: read the *caller's* PowerModel via stack
    //      inspection of ApplierContext (tempStrWrapper) — simpler workaround:
    //      always mark as temporary when the active source's CardModel /
    //      PotionModel / RelicModel declares a TempStr power (rare), or just
    //      accept that turn-end revert clears based on SetAmount sign.

    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.SetAmount))]
    [HarmonyPrefix]
    public static void BeforeSetAmount_StrTracking(PowerModel __instance, out int __state)
    {
        __state = __instance.Amount;
    }

    [HarmonyPatch(typeof(PowerModel), nameof(PowerModel.SetAmount))]
    [HarmonyPostfix]
    public static void AfterSetAmount_StrTracking(PowerModel __instance, int amount, int __state)
    {
        Safe.Run(() =>
        {
            if (__instance is not StrengthPower) return;
            var owner = __instance.Owner;
            if (owner == null || owner.IsPlayer) return;

            // Delta = new - old. Negative delta = reduction.
            int oldAmount = __state;
            int newAmount = __instance.Amount; // or `amount`; SetAmount just set it
            int delta = newAmount - oldAmount;
            if (delta >= 0)
            {
                // Positive delta on an enemy's StrengthPower means either a
                // TempStr revert at turn end or some unusual buff. If we are
                // inside a TempStrengthPower.AfterTurnEnd call (detected via
                // ContributionMap.RevertingTempStrSource AsyncLocal tag set
                // by TempStrengthRevertPatch.BeforeTempStrRevert), consume
                // from the EXACT matching source entry so permanent
                // reductions (Malaise etc.) are not eaten by LIFO when a
                // temp reduction (Piercing Wail) reverts. Fall back to LIFO
                // only when the tag is absent (rare: non-TempStr buff paths).
                if (delta > 0)
                {
                    var revertSource = ContributionMap.Instance.RevertingTempStrSource;
                    if (revertSource.HasValue)
                    {
                        ContributionMap.Instance.ConsumeReductionFromSource(
                            owner.GetHashCode(), revertSource.Value.SourceId, delta);
                    }
                    else
                    {
                        ContributionMap.Instance.ReduceRecordedStrReduction(
                            owner.GetHashCode(), delta);
                    }
                }
                return;
            }

            // Source attribution: auto root > power > relic > potion > card
            var tracker = CombatTracker.Instance;
            string? sourceId = null;
            string sourceType = "card";
            if (tracker.ActiveAutoRootId != null)
            {
                sourceId = tracker.ActiveAutoRootId;
                sourceType = tracker.ActiveAutoRootType ?? "card";
            }
            else if (tracker.ActivePowerSourceId != null)
            {
                sourceId = tracker.ActivePowerSourceId;
                sourceType = tracker.ActivePowerSourceType ?? "card";
            }
            else if (tracker.ActiveRelicId != null)
            {
                sourceId = tracker.ActiveRelicId;
                sourceType = "relic";
            }
            else if (tracker.ActivePotionId != null)
            {
                sourceId = tracker.ActivePotionId;
                sourceType = "potion";
            }
            else if (tracker.ActiveCardId != null)
            {
                sourceId = tracker.ActiveCardId;
                sourceType = "card";
            }
            if (sourceId == null) return;

            int reductionAmount = -delta;  // |delta|, positive
            // isTemporary=false here; TemporaryStrengthPower's revert is detected
            // via the positive-delta branch above (ReduceRecordedStrReduction).
            ContributionMap.Instance.RecordStrengthReduction(
                owner.GetHashCode(), sourceId, sourceType, reductionAmount, isTemporary: false);

            Safe.Info($"[StrReduction] enemy={owner.GetHashCode()} src={sourceId} old={oldAmount} new={newAmount} delta={delta} recorded={reductionAmount}");
        });
    }
}

// ═══════════════════════════════════════════════════════════
// TemporaryStrengthPower revert — mark source around the revert window
//
// TemporaryStrengthPower.AfterSideTurnEnd fires on each player/enemy turn end;
// when `side == Owner.Side`, it `await PowerCmd.Apply<StrengthPower>(+Amount)`
// to undo the temp strength. That fires StrengthPower.SetAmount with delta
// > 0 which our EnemyStrReductionPatch postfix interprets as "revert,
// consume from _enemyStrReductions".
//
// Problem with plain LIFO consumption: if the list has entries from both
// a TempStr source (e.g. Piercing Wail -8) and an earlier permanent
// source (e.g. Malaise -2), LIFO eats the LAST entry first — which may
// be the permanent source, losing accurate credit.
//
// Fix: use an AsyncLocal source tag set by the prefix here. Harmony
// prefix runs synchronously before the async state machine body; the
// body captures the current ExecutionContext (including our AsyncLocal)
// at its first await. The captured EC flows through all nested awaits
// in the body, so when the inner Apply<StrengthPower> reaches SetAmount
// our AsyncLocal is still set. Postfix (fires at first-await sync
// return) clears the caller-side value, so unrelated SetAmount calls
// outside the revert window are not affected.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class TempStrengthRevertPatch
{
    [HarmonyPatch(typeof(TemporaryStrengthPower), nameof(TemporaryStrengthPower.AfterSideTurnEnd))]
    [HarmonyPrefix]
    public static void BeforeTempStrRevert(TemporaryStrengthPower __instance)
    {
        Safe.Run(() =>
        {
            if (__instance.Owner == null || __instance.Owner.IsPlayer) return;
            var origin = __instance.OriginModel;
            var id = origin?.Id.Entry;
            if (string.IsNullOrEmpty(id)) return;

            string type = origin switch
            {
                CardModel   => "card",
                RelicModel  => "relic",
                PotionModel => "potion",
                _           => "card",
            };
            ContributionMap.Instance.RevertingTempStrSource = (id!, type);
        });
    }

    [HarmonyPatch(typeof(TemporaryStrengthPower), nameof(TemporaryStrengthPower.AfterSideTurnEnd))]
    [HarmonyPostfix]
    public static void AfterTempStrRevert()
    {
        Safe.Run(() => ContributionMap.Instance.RevertingTempStrSource = null);
    }
}

// ═══════════════════════════════════════════════════════════
// Card generation origin tracking (SpectrumShift + general)
// Records origin for cards generated via CardPileCmd.AddGeneratedCardsToCombat.
// ═══════════════════════════════════════════════════════════

public static class CardGenerationOriginPatch
{
    /// <summary>
    /// Register the postfix that matches the running game's signature.
    /// v0.111 passes a bool; v0.113 passes the creating Player. One DLL
    /// handles both without compile-time version symbols.
    /// </summary>
    public static void Patch(Harmony harmony)
    {
        var method = AccessTools.DeclaredMethod(
            typeof(Hook), "AfterCardGeneratedForCombat");
        if (method == null)
        {
            Safe.Warn("[CardGenerationOriginPatch] hook not found");
            return;
        }

        var parameters = method.GetParameters();
        if (parameters.Length == 3
            && parameters[1].ParameterType == typeof(CardModel)
            && parameters[2].ParameterType == typeof(Player))
        {
            harmony.Patch(method, postfix: new HarmonyMethod(
                typeof(CardGenerationOriginPatch),
                nameof(AfterCardGeneratedWithState)));
            Safe.Info("[CardGenerationOriginPatch] patched combat-state signature");
            return;
        }

        if (parameters.Length == 2)
        {
            if (parameters[1].ParameterType == typeof(Player))
            {
                harmony.Patch(method, postfix: new HarmonyMethod(
                    typeof(CardGenerationOriginPatch),
                    nameof(AfterCardGeneratedWithCreator)));
                Safe.Info("[CardGenerationOriginPatch] patched creator signature");
                return;
            }

            if (parameters[1].ParameterType == typeof(bool))
            {
                harmony.Patch(method, postfix: new HarmonyMethod(
                    typeof(CardGenerationOriginPatch),
                    nameof(AfterCardGeneratedWithFlag)));
                Safe.Info("[CardGenerationOriginPatch] patched bool signature");
                return;
            }
        }

        Safe.Warn($"[CardGenerationOriginPatch] unsupported signature: {method}");
    }

    public static void AfterCardGeneratedWithState(
        MegaCrit.Sts2.Core.Combat.ICombatState __0,
        CardModel __1,
        Player? __2)
    {
        Safe.Run(() =>
        {
            if (__2 == null) return;
            RecordCardOriginInternal(__1);
        });
    }

    public static void AfterCardGeneratedWithCreator(CardModel __0, Player? __1)
    {
        Safe.Run(() =>
        {
            if (__1 == null) return;
            RecordCardOriginInternal(__0);
        });
    }

    public static void AfterCardGeneratedWithFlag(CardModel __0, bool __1)
    {
        Safe.Run(() =>
        {
            if (!__1) return;
            RecordCardOriginInternal(__0);
        });
    }

    private static void RecordCardOriginInternal(CardModel card)
    {
        // Use the live context directly. Looking the source up by powerId in
        // the global _powerSources map dropped enemy/self power sources and
        // resolved the wrong entry when several cards had applied the same
        // power. Priority matches ResolveSource: power > relic > potion > card.
        var tracker = CombatTracker.Instance;

        // Auto-played cards generate children for the root source, not for
        // the auto-played card itself.
        if (tracker.ActiveAutoRootId != null)
        {
            CombatTracker.Instance.RecordCardOrigin(
                card.GetHashCode(), tracker.ActiveAutoRootId,
                tracker.ActiveAutoRootType ?? "card");
            return;
        }

        if (tracker.ActivePowerSourceId != null)
        {
            CombatTracker.Instance.RecordCardOrigin(
                card.GetHashCode(), tracker.ActivePowerSourceId,
                tracker.ActivePowerSourceType ?? "power");
            return;
        }

        if (tracker.ActiveRelicId != null)
        {
            CombatTracker.Instance.RecordCardOrigin(
                card.GetHashCode(), tracker.ActiveRelicId, "relic");
            return;
        }

        if (tracker.ActivePotionId != null)
        {
            // Potion-generated cards must carry the potion origin so a
            // subsequent SetToFreeThisTurn is recognized as generated-and-free
            // instead of being credited as an energy saving.
            CombatTracker.Instance.RecordCardOrigin(
                card.GetHashCode(), tracker.ActivePotionId, "potion");
            return;
        }

        if (tracker.ActiveCardId != null)
        {
            CombatTracker.Instance.RecordCardOrigin(
                card.GetHashCode(), tracker.ActiveCardId, "card");
        }
    }
}

// ═══════════════════════════════════════════════════════════
// Osty Summon HP tracking
// Records the actual Max HP added to Osty, split by source. The same
// stack remains available for PetWasted's remaining-HP calculation.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class OstySummonPatch
{
    public sealed class PendingSummon
    {
        public Player Summoner { get; }
        public List<(string sourceId, string sourceType, int amount)> Shares { get; }
        public int Actual { get; set; }

        public PendingSummon(Player summoner, List<(string sourceId, string sourceType, int amount)> shares)
        {
            Summoner = summoner;
            Shares = shares;
        }
    }

    private static readonly AsyncLocal<Stack<PendingSummon>?> _pendingSummons = new();

    /// <summary>
    /// Capture the source shares before the game applies Hook.ModifySummonAmount.
    /// The synchronous hook postfix records the actual amount; the async
    /// OstyCmd.Summon postfix consumes it without reading a Task result.
    /// </summary>
    [HarmonyPatch(typeof(OstyCmd), nameof(OstyCmd.Summon))]
    [HarmonyPrefix]
    public static void BeforeSummon(Player summoner, decimal amount, AbstractModel? source,
        out PendingSummon? __state)
    {
        __state = null;
        if (!CombatHistoryPatch.IsLocalPlayer(summoner)) return;

        int summonAmount = (int)amount;
        if (summonAmount <= 0) return;

        var shares = new List<(string sourceId, string sourceType, int amount)>();
        try
        {
            if (CombatTracker.Instance.ActiveAutoRootId != null)
            {
                shares.Add((CombatTracker.Instance.ActiveAutoRootId!,
                    CombatTracker.Instance.ActiveAutoRootType ?? "card", summonAmount));
            }
            else if (source is CardModel card)
            {
                shares.Add((card.Id.Entry ?? "unknown", "card", summonAmount));
            }
            else if (source is RelicModel relic)
            {
                shares.Add((relic.Id.Entry ?? "unknown", "relic", summonAmount));
            }
            else if (source is PotionModel potion)
            {
                shares.Add((potion.Id.Entry ?? "unknown", "potion", summonAmount));
            }
            else if (source is PowerModel power)
            {
                // SummonNextTurnPower (Invoke), DevourLifePower, SicEmPower and
                // future mod powers pass the power itself as the source. Resolve
                // the card/relic/potion that applied that power. If the source
                // map is empty, keep the power id instead of "unknown".
                var distributed = ContributionMap.Instance.DistributeByPowerSources(
                    power.Id.Entry ?? "unknown", summonAmount);
                foreach (var entry in distributed)
                    shares.Add(entry);
            }
            else
            {
                // Fallback: check power source context (e.g., DevourLifePower, SicEmPower)
                var powerSrcId = CombatTracker.Instance.ActivePowerSourceId;
                if (powerSrcId != null)
                {
                    shares.Add((powerSrcId,
                        CombatTracker.Instance.ActivePowerSourceType ?? "card", summonAmount));
                }
                else
                {
                    shares.Add((CombatTracker.Instance.ActiveCardId ?? "unknown", "card", summonAmount));
                }
            }
        }
        catch (Exception ex)
        {
            // Never drop a local summon silently if source resolution failed.
            shares.Add(("UNTRACKED", "untracked", Math.Max(1, summonAmount)));
            Safe.Warn($"[OstySummonPatch.Prefix] {ex.Message}");
        }

        if (shares.Count == 0) return;
        __state = new PendingSummon(summoner, shares);
        _pendingSummons.Value ??= new Stack<PendingSummon>();
        _pendingSummons.Value.Push(__state);
    }

    /// <summary>
    /// OstyCmd.Summon is async: a postfix __result is the Task, not the
    /// SummonResult. The synchronous hook runs inside the async body, so
    /// record the actual value here and consume it in AfterSummon.
    /// </summary>
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifySummonAmount))]
    [HarmonyPostfix]
    public static void AfterModifySummonAmount(Player summoner, decimal __result)
    {
        var stack = _pendingSummons.Value;
        if (stack == null || stack.Count == 0) return;
        var pending = stack.Peek();
        if (!ReferenceEquals(pending.Summoner, summoner)) return;
        pending.Actual = Math.Max(0, (int)__result);
    }

    [HarmonyPatch(typeof(OstyCmd), nameof(OstyCmd.Summon))]
    [HarmonyPostfix]
    public static void AfterSummon(PendingSummon? __state)
    {
        Safe.Run(() =>
        {
            if (__state == null) return;
            try
            {
                int actual = __state.Actual;
                if (actual <= 0) return;

                var allocations = AllocateActual(__state.Shares, actual);
                foreach (var entry in allocations)
                {
                    if (entry.amount <= 0 || string.IsNullOrEmpty(entry.sourceId)) continue;
                    CombatTracker.Instance.OnOstySummoned(entry.sourceId, entry.sourceType, entry.amount);
                }
            }
            finally
            {
                PopPending(__state);
            }
        });
    }

    private static void PopPending(PendingSummon pending)
    {
        var stack = _pendingSummons.Value;
        if (stack == null || stack.Count == 0) return;
        if (ReferenceEquals(stack.Peek(), pending))
        {
            stack.Pop();
            return;
        }

        // Defensive fallback for an unexpected nested order: remove only this
        // instance, leaving other pending summons intact.
        var kept = new Stack<PendingSummon>();
        while (stack.Count > 0)
        {
            var item = stack.Pop();
            if (!ReferenceEquals(item, pending)) kept.Push(item);
        }
        while (kept.Count > 0) stack.Push(kept.Pop());
    }

    /// <summary>
    /// Scale raw source shares to the actual summon amount. The last source
    /// receives the integer remainder so the sum is exact.
    /// </summary>
    private static List<(string sourceId, string sourceType, int amount)> AllocateActual(
        List<(string sourceId, string sourceType, int amount)> shares, int actual)
    {
        var result = new List<(string sourceId, string sourceType, int amount)>();
        if (shares.Count == 0) return result;

        int rawTotal = 0;
        foreach (var share in shares)
            rawTotal += Math.Max(0, share.amount);
        if (rawTotal <= 0)
        {
            result.Add((shares[0].sourceId, shares[0].sourceType, actual));
            return result;
        }

        int allocated = 0;
        for (int i = 0; i < shares.Count; i++)
        {
            var share = shares[i];
            int amount = i == shares.Count - 1
                ? actual - allocated
                : (int)((long)actual * Math.Max(0, share.amount) / rawTotal);
            allocated += amount;
            if (amount > 0)
                result.Add((share.sourceId, share.sourceType, amount));
        }
        return result;
    }
}

// ═══════════════════════════════════════════════════════════
// Doom kill damage attribution
// Captures enemy HP before DoomKill, attributes as damage after.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class DoomKillPatch
{
    /// <summary>
    /// Before DoomPower.DoomKill executes, capture each creature's current HP.
    /// After kill, attribute total HP as damage to Doom source.
    /// </summary>
    [HarmonyPatch(typeof(DoomPower), nameof(DoomPower.DoomKill))]
    [HarmonyPrefix]
    public static void BeforeDoomKill(IReadOnlyList<Creature> creatures)
    {
        Safe.Run(() =>
        {
            foreach (var creature in creatures)
            {
                if (creature == null || !creature.IsAlive) continue;
                int hp = (int)creature.CurrentHp;
                if (hp > 0)
                {
                    CombatTracker.Instance.OnDoomTargetCapture(creature.GetHashCode(), hp);
                }
            }
        });
    }

    [HarmonyPatch(typeof(DoomPower), nameof(DoomPower.DoomKill))]
    [HarmonyPostfix]
    public static void AfterDoomKill()
    {
        Safe.Run(() =>
        {
            CombatTracker.Instance.OnDoomKillsCompleted();
        });
    }
}

// ═══════════════════════════════════════════════════════════
// Osty death tracking
// When Osty is killed (BoneShards sacrifice, Sacrifice card, combat death),
// clears the LIFO HP stack. BoneShards/Sacrifice record wasted HP separately;
// player-death cleanup records nothing.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class OstyDeathPatch
{
    /// <summary>
    /// v0.113 adds a CardModel overload and routes BoneShards/Sacrifice
    /// through it; both single-creature overloads delegate to the collection
    /// overload. v0.111 only has the collection overload without CardModel.
    /// Patch the collection overload so one prefix observes every Osty death,
    /// with no duplicate trigger from the 2-parameter single overload.
    /// </summary>
    [HarmonyTargetMethods]
    public static IEnumerable<MethodBase> TargetMethods()
    {
        var tagged = AccessTools.Method(typeof(CreatureCmd), "Kill", new Type[]
        {
            typeof(IReadOnlyCollection<Creature>),
            typeof(CardModel),
            typeof(bool),
        });
        if (tagged != null)
        {
            Safe.Info("[OstyDeathPatch] patched collection Kill(Creature, CardModel?, bool)");
            yield return tagged;
            yield break;
        }

        var legacy = AccessTools.Method(typeof(CreatureCmd), "Kill", new Type[]
        {
            typeof(IReadOnlyCollection<Creature>),
            typeof(bool),
        });
        if (legacy != null)
        {
            Safe.Info("[OstyDeathPatch] patched collection Kill(Creature, bool)");
            yield return legacy;
            yield break;
        }

        Safe.Warn("[OstyDeathPatch] no collection CreatureCmd.Kill overload found");
    }

    [HarmonyPrefix]
    public static void BeforeKill(IReadOnlyCollection<Creature> creatures)
    {
        Safe.Run(() =>
        {
            if (creatures == null) return;
            foreach (var creature in creatures)
            {
                if (creature?.Monster is not Osty) continue;
                // Multiplayer: only the local player's Osty HP pool belongs
                // to the local contribution ledger.
                if (!CombatHistoryPatch.IsLocalPlayer(creature.PetOwner)) continue;
                // Player-death cleanup kills Osty after the owner dies. That
                // is not an intentional BoneShards/Sacrifice kill.
                bool ownerAlive = creature.PetOwner?.Creature is { IsDead: false };
                CombatTracker.Instance.OnOstyKilled((int)creature.CurrentHp, ownerAlive);
                return;
            }
        });
    }
}

// NOTE: NecrobinderPowerHookContextPatch removed — consolidated into PowerHookContextPatcher.

// ═══════════════════════════════════════════════════════════
// Defect Orb contribution tracking
// Records which card channeled each orb, sets orb context during
// passive/evoke so damage/block/energy is attributed to the channeling card.
// Focus bonus is split out as ModifierDamage/ModifierBlock.
// ═══════════════════════════════════════════════════════════

[HarmonyPatch]
public static class OrbChanneledPatch
{
    /// <summary>
    /// After an orb is channeled, record the source card/relic that channeled it.
    /// Uses zero-parameter postfix to avoid Harmony parameter name mismatch issues.
    /// Reads the last orb from OrbQueue directly.
    /// </summary>
    [HarmonyPatch(typeof(CombatHistory), nameof(CombatHistory.OrbChanneled))]
    [HarmonyPostfix]
    public static void AfterOrbChanneled()
    {
        Safe.Run(() =>
        {
            // Auto root > power > relic > card. When Storm channels during
            // another card's play, the power source wins; inside an auto-play
            // chain the root card owns the orb.
            string? sourceId = CombatTracker.Instance.ActiveAutoRootId;
            string sourceType = CombatTracker.Instance.ActiveAutoRootType ?? "card";

            if (sourceId == null)
            {
                sourceId = CombatTracker.Instance.ActivePowerSourceId;
                sourceType = CombatTracker.Instance.ActivePowerSourceType ?? "card";
            }
            if (sourceId == null)
            {
                sourceId = CombatTracker.Instance.ActiveRelicId;
                sourceType = "relic";
            }
            if (sourceId == null)
            {
                sourceId = CombatTracker.Instance.ActiveCardId;
                sourceType = "card";
            }
            if (sourceId == null) return;

            // Get the most recently channeled orb from the player's orb queue
            var combatState = CombatManager.Instance.DebugOnlyGetState();
            if (combatState == null) return;
            var player = MegaCrit.Sts2.Core.Context.LocalContext.GetMe(combatState);
            if (player == null) return;
            var orbs = player.PlayerCombatState.OrbQueue.Orbs;
            if (orbs.Count == 0) return;
            var orb = orbs[orbs.Count - 1]; // last channeled

            string orbType = orb switch
            {
                LightningOrb => "lightning",
                FrostOrb => "frost",
                DarkOrb => "dark",
                PlasmaOrb => "plasma",
                GlassOrb => "glass",
                _ => "unknown"
            };

            Godot.GD.Print($"[OrbTrack] Channel: hash={orb.GetHashCode()}, type={orbType}, source={sourceId}");
            ContributionMap.Instance.RecordOrbSource(
                orb.GetHashCode(), sourceId, sourceType, orbType);
        });
    }
}

[HarmonyPatch]
public static class OrbPassivePatch
{
    /// <summary>
    /// Hook.ModifyOrbPassiveTriggerCount postfix — tracks whether a modifying
    /// model (relic/power) raised the count. When it did, the *extra* trigger
    /// attributes to the modifying entity (e.g. GoldPlatedCables adds +1 to
    /// the front orb and that extra passive should go to the cables, not the
    /// orb's channeling card). Reset the per-orb counter each time the game
    /// recomputes so we start fresh per orb-passive batch.
    /// </summary>
    [HarmonyPatch(typeof(Hook), nameof(Hook.ModifyOrbPassiveTriggerCount))]
    [HarmonyPostfix]
    public static void AfterModifyOrbPassiveTriggerCount(int __result, OrbModel orb, int triggerCount, List<AbstractModel> modifyingModels)
    {
        Safe.Run(() =>
        {
            if (orb == null) return;
            int hash = orb.GetHashCode();
            ContributionMap.Instance.ResetOrbPassiveTriggerCount(hash);
            if (__result > triggerCount && modifyingModels != null && modifyingModels.Count > 0)
            {
                var last = modifyingModels[modifyingModels.Count - 1];
                var id = last.Id.Entry;
                if (!string.IsNullOrEmpty(id))
                {
                    string type = last is RelicModel ? "relic"
                                : last is PowerModel ? "power"
                                : "relic";
                    ContributionMap.Instance.SetOrbExtraTriggerSource(hash, id, type);
                }
            }
            else
            {
                ContributionMap.Instance.ClearOrbExtraTriggerSource(hash);
            }
        });
    }

    [HarmonyPatch(typeof(OrbCmd), nameof(OrbCmd.Passive))]
    [HarmonyPrefix]
    public static void BeforeOrbPassiveStatic(OrbModel orb)
    {
        Safe.Run(() => SetOrbContextForPassive(orb));
    }

    public static void PatchOrbTurnEndTriggers(Harmony harmony)
    {
        // AsyncLocal design: prefix sets _activeOrbContext (AsyncLocal), postfix
        // clears it in the caller's EC. Harmony postfix on an async method fires
        // when the method synchronously returns (i.e. after the state machine
        // suspends at its first await) — that's BEFORE the orb body's awaited
        // continuations resume, and BEFORE the caller's own `await` captures its
        // EC. So postfix clearing here does NOT zero out the orb body's
        // continuation view (it kept its pre-suspend captured EC with the set
        // value) but DOES clear the caller's EC so no leak to subsequent hooks.
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(OrbPassivePatch), nameof(BeforeOrbTurnEnd)));
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(OrbPassivePatch), nameof(AfterOrbTurnEnd)));
        var beforeTurnEndOrbs = new[] {
            typeof(LightningOrb), typeof(FrostOrb), typeof(DarkOrb), typeof(GlassOrb)
        };
        foreach (var t in beforeTurnEndOrbs)
        {
            try
            {
                var m = AccessTools.Method(t, "BeforeTurnEndOrbTrigger");
                if (m != null && m.DeclaringType == t)
                    harmony.Patch(m, prefix, postfix);
                else
                    Godot.GD.Print($"[OrbPatch] Skipped {t.Name}.BeforeTurnEndOrbTrigger (not overridden)");
            }
            catch (System.Exception ex)
            {
                Safe.Warn($"[OrbPatch] Failed {t.Name}.BeforeTurnEndOrbTrigger: {ex.Message}");
            }
        }

        try
        {
            var m = AccessTools.Method(typeof(PlasmaOrb), "AfterTurnStartOrbTrigger");
            if (m != null) harmony.Patch(m, prefix, postfix);
        }
        catch (System.Exception ex)
        {
            Safe.Warn($"[OrbPatch] Failed PlasmaOrb.AfterTurnStartOrbTrigger: {ex.Message}");
        }
    }

    public static void BeforeOrbTurnEnd(OrbModel __instance)
    {
        Safe.Run(() => SetOrbContextForPassive(__instance));
    }

    public static void AfterOrbTurnEnd()
    {
        Safe.Run(() => ContributionMap.Instance.ClearActiveOrbContext());
    }

    private static void SetOrbContextForPassive(OrbModel orb)
    {
        var source = ContributionMap.Instance.GetOrbSource(orb.GetHashCode());
        if (source == null) return;

        int hash = orb.GetHashCode();
        int triggerIdx = ContributionMap.Instance.IncrementOrbPassiveTriggerCount(hash);
        if (triggerIdx > 1)
        {
            var extra = ContributionMap.Instance.GetOrbExtraTriggerSource(hash);
            if (extra.HasValue)
            {
                ContributionMap.Instance.SetActiveOrbContext(
                    extra.Value.id, extra.Value.type, source.OrbType);
                SetOrbValueContribs(orb);
                return;
            }
        }

        bool duringCardPlay = CombatTracker.Instance.ActiveCardId != null;
        if (duringCardPlay && ContributionMap.Instance.OrbFirstTriggerUsed)
        {
            ContributionMap.Instance.ClearActiveOrbContext();
            SetOrbValueContribs(orb);
            return;
        }

        ContributionMap.Instance.SetActiveOrbContext(
            source.SourceId, source.SourceType, source.OrbType);
        if (duringCardPlay) ContributionMap.Instance.MarkOrbFirstTriggerUsed();
        SetOrbValueContribs(orb);
    }

    [HarmonyPatch(typeof(OrbCmd), nameof(OrbCmd.Passive))]
    [HarmonyPostfix]
    public static void AfterOrbPassive()
    {
        Safe.Run(() => ContributionMap.Instance.ClearActiveOrbContext());
    }

    /// <summary>
    /// Record all orb value modifiers (Focus power + relics like Infused Core).
    /// </summary>
    internal static void SetOrbValueContribs(OrbModel orb)
    {
        if (orb is PlasmaOrb) return;
        var player = orb.Owner;
        if (player?.Creature == null) return;

        var focusSource = ContributionMap.Instance.GetPowerSource("FOCUS_POWER")
                       ?? ContributionMap.Instance.GetPowerSource("FOCUS");
        if (focusSource != null)
        {
            var focusPower = player.Creature.GetPower<FocusPower>();
            if (focusPower != null && focusPower.Amount > 0)
                ContributionMap.Instance.AddOrbValueContrib(
                    focusSource.SourceId, focusSource.SourceType,
                    (int)focusPower.Amount);
        }

        if (orb is LightningOrb)
        {
            var infusedCore = player.GetRelic<InfusedCore>();
            if (infusedCore != null)
            {
                int extra = (int)infusedCore.DynamicVars["ExtraDamage"].BaseValue;
                if (extra > 0)
                    ContributionMap.Instance.AddOrbValueContrib(
                        "INFUSED_CORE", "relic", extra);
            }
        }
    }
}

[HarmonyPatch]
public static class OrbEvokePatch
{
    /// <summary>
    /// Before orb evoke, set orb context and compute Focus split.
    /// We patch EvokeNext and EvokeLast since the private Evoke method isn't directly patchable.
    /// The orb to be evoked is the front (EvokeNext) or last (EvokeLast) of the queue.
    /// </summary>
    // EvokeNext/EvokeLast are static async methods — Harmony patches unreliable.
    // Instead, patch each orb type's Evoke instance method directly via PatchOrbEvokeMethods.

    public static void PatchOrbEvokeMethods(Harmony harmony)
    {
        // Same AsyncLocal design as PatchOrbTurnEndTriggers: prefix sets, postfix
        // clears the caller-flow view. Body's captured EC at the first internal
        // await keeps the set value, so evoke-originated damage/block still
        // attribute correctly; subsequent hooks in the caller's flow see null.
        var prefix = new HarmonyMethod(AccessTools.Method(typeof(OrbEvokePatch), nameof(BeforeOrbEvoke)));
        var postfix = new HarmonyMethod(AccessTools.Method(typeof(OrbEvokePatch), nameof(AfterOrbEvoke)));
        var orbTypes = new System.Type[] {
            typeof(LightningOrb), typeof(FrostOrb), typeof(DarkOrb),
            typeof(PlasmaOrb), typeof(GlassOrb)
        };
        foreach (var t in orbTypes)
        {
            try
            {
                var methods = t.GetMethods(System.Reflection.BindingFlags.Instance
                    | System.Reflection.BindingFlags.Public
                    | System.Reflection.BindingFlags.NonPublic
                    | System.Reflection.BindingFlags.DeclaredOnly);
                var m = System.Array.Find(methods, mi => mi.Name == "Evoke");
                if (m != null)
                {
                    harmony.Patch(m, prefix, postfix);
                    Godot.GD.Print($"[OrbEvokePatch] Patched {t.Name}.Evoke");
                }
                else
                {
                    Godot.GD.Print($"[OrbEvokePatch] {t.Name}.Evoke not found (declared methods: {string.Join(", ", methods.Select(mi => mi.Name))})");
                }
            }
            catch (System.Exception ex)
            {
                Safe.Warn($"[OrbEvokePatch] Failed {t.Name}.Evoke: {ex.Message}");
            }
        }
    }

    public static void BeforeOrbEvoke(OrbModel __instance)
    {
        Safe.Run(() => SetOrbEvokeContext(__instance));
    }

    public static void AfterOrbEvoke()
    {
        Safe.Run(() => ContributionMap.Instance.ClearActiveOrbContext());
    }

    private static void SetOrbEvokeContext(OrbModel orb)
    {
        var source = ContributionMap.Instance.GetOrbSource(orb.GetHashCode());
        if (source == null) return;

        bool duringCardPlay = CombatTracker.Instance.ActiveCardId != null;
        if (duringCardPlay && ContributionMap.Instance.OrbFirstTriggerUsed)
        {
            ContributionMap.Instance.ClearActiveOrbContext();
            OrbPassivePatch.SetOrbValueContribs(orb);
            return;
        }

        ContributionMap.Instance.SetActiveOrbContext(
            source.SourceId, source.SourceType, source.OrbType);

        if (duringCardPlay)
            ContributionMap.Instance.MarkOrbFirstTriggerUsed();

        OrbPassivePatch.SetOrbValueContribs(orb);
    }
}

// NOTE: All PowerHookContext patches (Ironclad, Silent, Defect, Necrobinder,
// Regent, Shared) are applied via PowerHookContextPatcher.PatchAll()
// in CommunityStatsMod.Initialize(), NOT via [HarmonyPatch] attributes.

