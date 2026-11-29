#!/usr/bin/env python3
"""Compare CombatOracleProbe output with the mod's per-combat contribution files.

The oracle is the game's own CombatHistory. It is not a copy of the mod's
attribution logic. The comparison is limited to facts that both sides can
prove: floors, damage to enemies, block actually consumed, card plays, bonus
draws, and block attribution context. Source-level split of strength/vulnerable
modifiers is not available from the event stream.
"""
from __future__ import annotations

import argparse
import collections
import glob
import json
import os
import sys
from typing import Any


def load_json(path: str) -> dict[str, Any]:
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def block_parts(source: dict[str, Any]) -> tuple[int, int]:
    consumed = int(source.get("EffectiveBlock", 0) or 0) + int(source.get("ModifierBlock", 0) or 0)
    upgrade = int(source.get("UpgradeBlock", 0) or 0)
    return consumed, upgrade


def block_total(source: dict[str, Any]) -> int:
    consumed, upgrade = block_parts(source)
    return consumed + upgrade


def source_totals(sources: list[dict[str, Any]]) -> dict[str, int]:
    manual_plays = sum(int(s.get("TimesPlayed", 0) or 0) for s in sources)
    auto_plays = sum(int(s.get("AutoPlayedCount", 0) or 0) for s in sources)
    consumed_block = sum(block_parts(s)[0] for s in sources)
    upgrade_block = sum(block_parts(s)[1] for s in sources)
    return {
        # Persisted combat files omit computed TotalDamage; sum the components.
        "damage": sum(
            int(s.get("DirectDamage", 0) or 0)
            + int(s.get("AttributedDamage", 0) or 0)
            + int(s.get("ModifierDamage", 0) or 0)
            + int(s.get("UpgradeDamage", 0) or 0)
            for s in sources
        ),
        # UpgradeBlock is a card-value measure, not necessarily consumed in
        # this combat. Compare actual consumption separately.
        "block": consumed_block,
        "upgrade_block": upgrade_block,
        "block_with_upgrade": consumed_block + upgrade_block,
        "plays": manual_plays + auto_plays,
        "manual_plays": manual_plays,
        "auto_plays": auto_plays,
        "draws": sum(int(s.get("CardsDrawn", 0) or 0) for s in sources),
        "heal": sum(int(s.get("HpHealed", 0) or 0) for s in sources),
        "untracked_block": sum(
            block_parts(s)[0]
            for s in sources
            if str(s.get("SourceId", "")) == "UNTRACKED"
        ),
        "untracked_damage": sum(
            int(s.get("DirectDamage", 0) or 0)
            + int(s.get("AttributedDamage", 0) or 0)
            + int(s.get("ModifierDamage", 0) or 0)
            + int(s.get("UpgradeDamage", 0) or 0)
            for s in sources
            if str(s.get("SourceId", "")) == "UNTRACKED"
        ),
    }


def oracle_totals(entries: list[dict[str, Any]]) -> dict[str, Any]:
    damage = 0
    blocked = 0
    plays = 0
    non_hand_draws = 0
    hand_draws_by_round: dict[int, int] = collections.defaultdict(int)
    hand_draws_by_phase: dict[tuple[int, int], int] = collections.defaultdict(int)
    has_hand_draw_phase = False
    card_plays: collections.Counter[str] = collections.Counter()
    damage_by_card: collections.Counter[str] = collections.Counter()
    powers: collections.Counter[str] = collections.Counter()
    block_gained_total = 0
    block_contextless_gained = 0
    block_by_context: collections.Counter[str] = collections.Counter()
    block_by_source: collections.Counter[str] = collections.Counter()

    # DamageGivenOracle is captured from Hook.AfterDamageGiven, which also
    # runs for the killing hit. DamageReceivedEntry is skipped for a lethal
    # hit when combat is already ending, so it is only a fallback.
    damage_entries = [e for e in entries if e.get("Type") == "DamageGivenOracle"]
    if not damage_entries:
        damage_entries = [e for e in entries if e.get("Type") == "DamageReceivedEntry"]

    for e in damage_entries:
        # The main mod does not count enemy-vs-enemy damage. Match that
        # semantic before comparing totals.
        if e.get("ReceiverSide") == "Enemy" and e.get("DealerSide") == "Enemy":
            continue
        # The main mod deliberately skips invincible enemy phases. Keep the
        # oracle on the same semantic by excluding those hits.
        if e.get("ReceiverSide") == "Enemy" and not e.get("ReceiverHpInfinite"):
            dmg = int(e.get("TotalDamage", 0) or 0)
            damage += dmg
            card_source = e.get("CardSource")
            if card_source:
                damage_by_card[card_source] += dmg
        if e.get("ReceiverSide") == "Player":
            blocked += int(e.get("BlockedDamage", 0) or 0)

    for e in entries:
        typ = e.get("Type", "")
        if typ == "CardDrawnEntry":
            if e.get("FromHandDraw"):
                round_no = int(e.get("Round", 0) or 0)
                hand_draws_by_round[round_no] += 1
                phase = e.get("HandDrawPhase")
                if phase is not None:
                    has_hand_draw_phase = True
                    hand_draws_by_phase[(round_no, int(phase))] += 1
            else:
                non_hand_draws += 1

        if typ == "CardPlayFinishedEntry":
            card = e.get("Card")
            if card:
                plays += 1
                card_plays[card] += 1
        elif typ == "PowerReceivedEntry":
            if e.get("DealerSide") == "Player" and e.get("Power"):
                powers[e["Power"]] += 1
        elif typ == "BlockGainedEntry" and e.get("ReceiverSide") == "Player":
            amount = int(e.get("Amount", 0) or 0)
            block_gained_total += amount
            context = str(e.get("BlockContext") or "unknown")
            source_id = str(e.get("BlockSourceId") or "")
            block_by_context[context] += amount
            if not source_id or source_id == "UNTRACKED" or context == "none":
                block_contextless_gained += amount
            else:
                block_by_source[source_id] += amount

    # The mod counts only draws beyond the base five in each hand-draw
    # phase. New Oracle data records HandDrawPhase; an extra turn can start
    # another five-card hand draw in the same round. Old data without the
    # field falls back to the round-level grouping used by 061-R.
    if has_hand_draw_phase:
        extra_hand_draws = sum(max(0, n - 5) for n in hand_draws_by_phase.values())
    else:
        extra_hand_draws = sum(max(0, n - 5) for n in hand_draws_by_round.values())
    return {
        "damage": damage,
        "block": blocked,
        "plays": plays,
        "draws": non_hand_draws + extra_hand_draws,
        "card_plays": card_plays,
        "damage_by_card": damage_by_card,
        "powers": powers,
        "block_gained_total": block_gained_total,
        "block_contextless_gained": block_contextless_gained,
        "block_by_context": block_by_context,
        "block_by_source": block_by_source,
        "hand_draw_phase_mode": has_hand_draw_phase,
    }


def discover_run(data_dir: str, run_key: str | None) -> tuple[str, str]:
    oracle_root = os.path.join(data_dir, "oracle")
    if not os.path.isdir(oracle_root):
        raise SystemExit(f"oracle directory not found: {oracle_root}")
    keys = sorted(
        (d for d in os.listdir(oracle_root) if os.path.isdir(os.path.join(oracle_root, d))),
        key=lambda d: os.path.getmtime(os.path.join(oracle_root, d)),
        reverse=True,
    )
    if not keys:
        raise SystemExit(f"no oracle run directories in {oracle_root}")
    key = run_key or keys[0]
    return key, os.path.join(oracle_root, key)


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--data-dir", default=os.path.join(os.environ.get("APPDATA", ""), "sts2_community_stats"))
    ap.add_argument("--run-key", default=None)
    ap.add_argument("--json", action="store_true")
    args = ap.parse_args()

    key, oracle_dir = discover_run(args.data_dir, args.run_key)
    mod_dir = os.path.join(args.data_dir, "contributions", key)
    oracle_files = sorted(glob.glob(os.path.join(oracle_dir, "oracle_*.json")))
    mod_files = sorted(glob.glob(os.path.join(mod_dir, "combat_*.json")))
    if not oracle_files:
        raise SystemExit(f"no oracle files in {oracle_dir}")
    if not mod_files:
        raise SystemExit(f"no mod combat files in {mod_dir}")

    oracle_by_floor: dict[int, list[dict[str, Any]]] = collections.defaultdict(list)
    for path in oracle_files:
        doc = load_json(path)
        oracle_by_floor[int(doc.get("Floor", 0) or 0)].append(doc)

    mod_by_floor: dict[int, list[dict[str, Any]]] = collections.defaultdict(list)
    for path in mod_files:
        doc = load_json(path)
        mod_by_floor[int(doc.get("Floor", 0) or 0)].append(doc)

    rows: list[dict[str, Any]] = []
    all_floors = sorted(set(oracle_by_floor) | set(mod_by_floor))
    for floor in all_floors:
        o_list = oracle_by_floor.get(floor, [])
        m_list = mod_by_floor.get(floor, [])
        o_entries = [e for o in o_list for e in o.get("Entries", [])]
        o = oracle_totals(o_entries)
        m_sources = [s for m in m_list for s in m.get("Sources", [])]
        m = source_totals(m_sources)
        mod_plays: collections.Counter[str] = collections.Counter()
        for source in m_sources:
            plays = int(source.get("TimesPlayed", 0) or 0) + int(source.get("AutoPlayedCount", 0) or 0)
            if plays:
                mod_plays[source.get("SourceId", "")] += plays
        card_diffs = {
            card: {"oracle": o["card_plays"].get(card, 0), "mod": mod_plays.get(card, 0)}
            for card in sorted(set(o["card_plays"]) | set(mod_plays))
            if o["card_plays"].get(card, 0) != mod_plays.get(card, 0)
        }
        status = "PASS"
        if not m_list:
            # A no-source event combat has nothing to persist: SaveCombat
            # intentionally does not write an empty contribution file. Keep
            # the oracle record as the evidence and mark it SKIP, not a
            # missing normal combat.
            if o_list and all(len(o.get("Sources", [])) == 0 for o in o_list):
                status = "SKIP_EMPTY"
            else:
                status = "MISSING_MOD"
        elif not o_list:
            status = "MISSING_ORACLE"
        else:
            checks = [
                ("damage", o["damage"], m["damage"]),
                ("block", o["block"], m["block"]),
                ("plays", o["plays"], m["plays"]),
                ("draws", o["draws"], m["draws"]),
            ]
            if any(a != b for _, a, b in checks):
                status = "DIFF"
            # An UNTRACKED block entry must fit inside the block gains that
            # the oracle observed without any attribution context. Otherwise
            # the mod claimed a context it did not have at gain time.
            if m["untracked_block"] > o["block_contextless_gained"]:
                status = "DIFF"

        encounter = next((x.get("EncounterId") for x in o_list if x.get("EncounterId")), None)
        reason = next((x.get("Reason") for x in o_list if x.get("Reason")), None)
        rows.append({
            "floor": floor,
            "status": status,
            "encounter": encounter,
            "reason": reason,
            "oracle": {k: o[k] for k in ("damage", "block", "plays", "draws")},
            "mod": {k: m[k] for k in ("damage", "block", "upgrade_block", "block_with_upgrade", "plays", "manual_plays", "auto_plays", "draws", "heal", "untracked_block", "untracked_damage")},
            "oracle_entry_count": len(o_entries),
            "mod_file_count": len(m_list),
            "oracle_block_gained_total": o["block_gained_total"],
            "oracle_block_contextless_gained": o["block_contextless_gained"],
            "oracle_block_by_context": dict(o["block_by_context"]),
            "oracle_block_by_source": dict(o["block_by_source"]),
            "oracle_card_plays": dict(o["card_plays"]),
            "oracle_damage_by_card": dict(o["damage_by_card"]),
            "oracle_powers": dict(o["powers"]),
            "card_play_diffs": card_diffs,
        })

    bad = [r for r in rows if r["status"] not in ("PASS", "SKIP_EMPTY")]
    skipped = [r for r in rows if r["status"] == "SKIP_EMPTY"]
    if args.json:
        print(json.dumps({"run_key": key, "rows": rows}, ensure_ascii=False, indent=2))
    else:
        print(f"run={key}")
        print(f"oracle_files={len(oracle_files)} mod_files={len(mod_files)}")
        print(f"{'floor':>5} {'status':<14} {'damage':>16} {'block':>14} {'upg':>5} {'plays':>12} {'draws':>12} {'untracked':>10} {'ctxless':>8}  encounter")
        for r in rows:
            o, m = r["oracle"], r["mod"]
            print(
                f"{r['floor']:>5} {r['status']:<14} "
                f"{o['damage']:>7}/{m['damage']:<7} "
                f"{o['block']:>6}/{m['block']:<6} "
                f"{m['upgrade_block']:>5} "
                f"{o['plays']:>5}/{m['plays']:<5} "
                f"{o['draws']:>5}/{m['draws']:<5} "
                f"{m['untracked_block']:>10} {r['oracle_block_contextless_gained']:>8}  "
                f"{r['encounter'] or ''}"
            )
        for r in rows:
            if r.get("card_play_diffs"):
                print(
                    f"  floor {r['floor']} card-level diffs={len(r['card_play_diffs'])}; "
                    "auto-played cards roll up to their root source"
                )
        total_untracked = sum(r["mod"]["untracked_block"] for r in rows)
        total_ctxless = sum(r["oracle_block_contextless_gained"] for r in rows)
        print(f"\nsummary: pass={len(rows)-len(bad)-len(skipped)} skip={len(skipped)} nonpass={len(bad)} total={len(rows)}")
        print(f"untracked_block={total_untracked} oracle_contextless_block_gained={total_ctxless}")
        for r in bad:
            print(f"  floor {r['floor']}: {r['status']} {r['encounter'] or ''}")
        for r in skipped:
            print(f"  floor {r['floor']}: SKIP_EMPTY {r['encounter'] or ''} reason={r['reason'] or ''}")
    return 0 if not bad else 1


if __name__ == "__main__":
    sys.exit(main())
