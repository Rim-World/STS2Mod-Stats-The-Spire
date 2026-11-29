#!/usr/bin/env python3
"""Replay UNTRACKED block consumption with turn boundaries.

The round-only replay in analyze_untracked.py merges all events that share
Oracle's Round number.  v0.114.0 has Pael's Eye extra turns: an extra player
turn shares the same Round, but the game clears block (and the mod clears its
block pool) at the start of that turn.  This tool parses the AutoSlay log for
turn starts, splits Oracle entries by player turn, and clears the pool at each
new turn.  It reproduces the v0.114.0 eight-floor difference and leaves the
v0.111.1 no-extra-turn run unchanged.
"""
from __future__ import annotations

import argparse
import collections
import glob
import json
import os
import re
import sys
from typing import Any


def load(path: str) -> dict[str, Any]:
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def parse_log(path: str) -> dict[int, dict[str, Any]]:
    floors: dict[int, dict[str, Any]] = {}
    floor: int | None = None
    turns: list[list[str]] = []
    current: list[str] | None = None
    extra = 0
    for line in open(path, encoding="utf-8", errors="replace"):
        m = re.search(r"CombatOracle\] start floor=(\d+)", line)
        if m:
            floor = int(m.group(1))
            turns = []
            current = None
            extra = 0
            continue
        m = re.search(r"CombatOracle\] wrote floor=(\d+)", line)
        if m:
            if floor is not None:
                floors[floor] = {"turns": turns, "extra": extra}
            floor = None
            continue
        if floor is None:
            continue
        if "taking an extra turn" in line:
            extra += 1
        m = re.search(r"TurnRewind: turn (\d+) started", line)
        if m:
            turns.append([])
            current = turns[-1]
            continue
        m = re.search(r"\[AutoSlay\] Playing (.+?)\s*$", line)
        if m and current is not None:
            current.append(m.group(1).strip())
    return floors


def actual_untracked(mod_dir: str) -> dict[int, int]:
    result: dict[int, int] = {}
    for path in glob.glob(os.path.join(mod_dir, "combat_*.json")):
        doc = load(path)
        result[int(doc.get("Floor", 0) or 0)] = sum(
            int(s.get("EffectiveBlock", 0) or 0)
            + int(s.get("ModifierBlock", 0) or 0)
            for s in doc.get("Sources", [])
            if str(s.get("SourceId", "")) == "UNTRACKED"
        )
    return result


def round_replay(entries: list[dict[str, Any]]) -> int:
    by_round: dict[int, list[tuple[str, int, str | None]]] = collections.defaultdict(list)
    for entry in entries:
        rnd = int(entry.get("Round", 0) or 0)
        if entry.get("Type") == "BlockGainedEntry" and entry.get("ReceiverSide") == "Player":
            amount = int(entry.get("Amount", 0) or 0)
            if amount > 0:
                by_round[rnd].append(("block", amount, entry.get("BlockSourceId")))
        elif entry.get("Type") == "DamageGivenOracle" and entry.get("ReceiverSide") == "Player":
            amount = int(entry.get("BlockedDamage", 0) or 0)
            if amount > 0:
                by_round[rnd].append(("damage", amount, None))

    simulated = 0
    for _, events in sorted(by_round.items()):
        queue: list[list[Any]] = []
        for typ, amount, source in events:
            if typ == "block":
                queue.append([amount, source])
                continue
            remaining = amount
            for chunk in queue:
                if remaining <= 0:
                    break
                take = min(int(chunk[0]), remaining)
                if take > 0 and chunk[1] is None:
                    simulated += take
                chunk[0] -= take
                remaining -= take
    return simulated


def turn_replay(entries: list[dict[str, Any]], turns: list[list[str]]) -> int:
    log_sequence = [(turn_index, card) for turn_index, cards in enumerate(turns) for card in cards]
    card_turn: dict[int, int] = {}
    j = 0
    for index, entry in enumerate(entries):
        if entry.get("Type") != "CardPlayStartedEntry":
            continue
        card = entry.get("Card")
        k = j
        while k < len(log_sequence) and log_sequence[k][1] != card:
            k += 1
        if k < len(log_sequence):
            card_turn[index] = log_sequence[k][0]
            j = k + 1

    # Assign every entry to the player turn whose card sequence owns it.
    assigned: list[int] = []
    current = 0
    boundaries: dict[int, int] = {}
    for index, entry in enumerate(entries):
        if index in card_turn and card_turn[index] > current:
            current = card_turn[index]
            boundaries[index] = current
        assigned.append(current)

    # Power ticks that happen after block clear but before the first card of
    # the new turn belong to the new turn (for example COOLANT on floor 31).
    for boundary, new_turn in boundaries.items():
        k = boundary - 1
        while k >= 0:
            entry = entries[k]
            if entry.get("Type") == "CardPlayStartedEntry":
                break
            if (
                entry.get("Type") == "BlockGainedEntry"
                and entry.get("ReceiverSide") == "Player"
                and entry.get("BlockContext") == "power"
            ):
                assigned[k] = new_turn
            k -= 1

    by_turn: dict[int, list[tuple[int, dict[str, Any]]]] = collections.defaultdict(list)
    for index, entry in enumerate(entries):
        by_turn[assigned[index]].append((index, entry))

    simulated = 0
    for _, indexed_entries in sorted(by_turn.items()):
        queue: list[list[Any]] = []
        for _, entry in sorted(indexed_entries):
            if entry.get("Type") == "BlockGainedEntry" and entry.get("ReceiverSide") == "Player":
                amount = int(entry.get("Amount", 0) or 0)
                if amount > 0:
                    queue.append([amount, entry.get("BlockSourceId")])
            elif entry.get("Type") == "DamageGivenOracle" and entry.get("ReceiverSide") == "Player":
                remaining = int(entry.get("BlockedDamage", 0) or 0)
                for chunk in queue:
                    if remaining <= 0:
                        break
                    take = min(int(chunk[0]), remaining)
                    if take > 0 and chunk[1] is None:
                        simulated += take
                    chunk[0] -= take
                    remaining -= take
    return simulated


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--data-dir", default=os.path.join(os.environ.get("APPDATA", ""), "sts2_community_stats"))
    ap.add_argument("--run-key", required=True)
    ap.add_argument("--log", required=True)
    ap.add_argument("--json", action="store_true")
    ap.add_argument("--strict", action="store_true")
    args = ap.parse_args()

    oracle_dir = os.path.join(args.data_dir, "oracle", args.run_key)
    mod_dir = os.path.join(args.data_dir, "contributions", args.run_key)
    log_floors = parse_log(args.log)
    actual = actual_untracked(mod_dir)

    rows: list[dict[str, Any]] = []
    for path in glob.glob(os.path.join(oracle_dir, "oracle_*.json")):
        doc = load(path)
        floor = int(doc.get("Floor", 0) or 0)
        entries = doc.get("Entries", [])
        info = log_floors.get(floor, {"turns": [], "extra": 0})
        round_sim = round_replay(entries)
        turn_sim = turn_replay(entries, info["turns"])
        # v0.114 extra turns need the turn-aware model.  Runs without extra
        # turns use the original round model; it matches those floors exactly.
        corrected = turn_sim if info["extra"] > 0 else round_sim
        rows.append({
            "floor": floor,
            "actual": actual.get(floor, 0),
            "round_sim": round_sim,
            "turn_sim": turn_sim,
            "corrected": corrected,
            "extra": info["extra"],
            "match": actual.get(floor, 0) == corrected,
        })
    rows.sort(key=lambda r: r["floor"])
    total_actual = sum(r["actual"] for r in rows)
    total_round = sum(r["round_sim"] for r in rows)
    total_corrected = sum(r["corrected"] for r in rows)
    mismatches = [r["floor"] for r in rows if not r["match"]]

    result = {
        "run_key": args.run_key,
        "actual_untracked": total_actual,
        "round_sim": total_round,
        "turnaware_sim": total_corrected,
        "match": total_actual == total_corrected,
        "mismatches": mismatches,
        "rows": rows,
    }
    if args.json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
    else:
        print(f"run={args.run_key}")
        print(f"actual={total_actual} round_sim={total_round} turnaware_sim={total_corrected} match={'yes' if total_actual == total_corrected else 'no'}")
        print(f"{'floor':>5} {'actual':>7} {'round':>7} {'turn':>7} {'extra':>6}")
        for r in rows:
            print(f"{r['floor']:>5} {r['actual']:>7} {r['round_sim']:>7} {r['turn_sim']:>7} {r['extra']:>6}")
    if args.strict and mismatches:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
