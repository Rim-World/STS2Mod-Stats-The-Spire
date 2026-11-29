#!/usr/bin/env python3
"""Reproduce the mod's UNTRACKED block attribution from game history.

The mod consumes a FIFO block pool when the player takes blocked damage.
This tool replays that pool from CombatOracleProbe data. It reports which
consumed block came from source-less block gains. This is analysis-only and
does not change game or mod state.
"""
from __future__ import annotations

import argparse
import collections
import glob
import json
import os
import sys
from typing import Any


def load(path: str) -> dict[str, Any]:
    with open(path, encoding="utf-8-sig") as f:
        return json.load(f)


def find_latest_run(data_dir: str) -> str:
    base = os.path.join(data_dir, "oracle")
    runs = [
        os.path.basename(p)
        for p in glob.glob(os.path.join(base, "*"))
        if os.path.isdir(p)
    ]
    if not runs:
        raise SystemExit(f"no oracle runs in {base}")
    return max(runs, key=lambda x: int(x.split("_", 1)[0]))


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--data-dir", default=os.path.join(os.environ.get("APPDATA", ""), "sts2_community_stats"))
    ap.add_argument("--run-key", default=None)
    ap.add_argument("--json", action="store_true")
    ap.add_argument("--strict", action="store_true")
    args = ap.parse_args()

    key = args.run_key or find_latest_run(args.data_dir)
    oracle_dir = os.path.join(args.data_dir, "oracle", key)
    mod_dir = os.path.join(args.data_dir, "contributions", key)
    oracle_paths = sorted(glob.glob(os.path.join(oracle_dir, "oracle_*.json")))
    mod_paths = glob.glob(os.path.join(mod_dir, "combat_*.json"))
    if not oracle_paths:
        raise SystemExit(f"no oracle files in {oracle_dir}")
    if not mod_paths:
        raise SystemExit(f"no mod combat files in {mod_dir}")

    actual: dict[int, int] = {}
    for path in mod_paths:
        doc = load(path)
        actual[int(doc.get("Floor", 0) or 0)] = sum(
            int(s.get("EffectiveBlock", 0) or 0)
            + int(s.get("ModifierBlock", 0) or 0)
            for s in doc.get("Sources", [])
            if str(s.get("SourceId", "")) == "UNTRACKED"
        )

    by_floor: dict[int, list[dict[str, Any]]] = collections.defaultdict(list)
    for path in oracle_paths:
        doc = load(path)
        by_floor[int(doc.get("Floor", 0) or 0)].append(doc)

    unknown_gain_amounts: collections.Counter[int] = collections.Counter()
    rows: list[dict[str, Any]] = []
    for floor in sorted(set(by_floor) | set(actual)):
        docs = by_floor.get(floor, [])
        by_round: dict[int, list[tuple[str, int, str | None]]] = collections.defaultdict(list)
        for doc in docs:
            for entry in doc.get("Entries", []):
                typ = entry.get("Type")
                rnd = int(entry.get("Round", 0) or 0)
                if typ == "BlockGainedEntry" and entry.get("ReceiverSide") == "Player":
                    amount = int(entry.get("Amount", 0) or 0)
                    if amount > 0:
                        by_round[rnd].append(("block", amount, entry.get("BlockSourceId")))
                        if entry.get("BlockSourceId") is None:
                            unknown_gain_amounts[amount] += 1
                elif typ == "DamageGivenOracle" and entry.get("ReceiverSide") == "Player":
                    amount = int(entry.get("BlockedDamage", 0) or 0)
                    if amount > 0:
                        by_round[rnd].append(("damage", amount, None))

        simulated = 0
        consumed_unknown: list[tuple[int, int]] = []
        for rnd, events in sorted(by_round.items()):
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
                        consumed_unknown.append((rnd, take))
                    chunk[0] -= take
                    remaining -= take

        rows.append({
            "floor": floor,
            "actual_untracked": actual.get(floor, 0),
            "simulated_untracked": simulated,
            "match": actual.get(floor, 0) == simulated,
            "consumed_unknown": consumed_unknown,
        })

    total_actual = sum(r["actual_untracked"] for r in rows)
    total_sim = sum(r["simulated_untracked"] for r in rows)
    mismatches = [r for r in rows if not r["match"]]
    result = {
        "run_key": key,
        "actual_untracked": total_actual,
        "simulated_untracked": total_sim,
        "match": total_actual == total_sim,
        "unknown_gain_amounts": dict(sorted(unknown_gain_amounts.items())),
        "mismatches": mismatches,
        "rows": rows,
    }

    if args.json:
        print(json.dumps(result, ensure_ascii=False, indent=2))
    else:
        print(f"run={key}")
        print(f"actual_untracked={total_actual} simulated_untracked={total_sim} match={'yes' if total_actual == total_sim else 'no'}")
        print(f"source_less_block_gain_amounts={dict(sorted(unknown_gain_amounts.items()))}")
        print(f"{'floor':>5} {'actual':>7} {'sim':>7}  consumed_unknown")
        for r in rows:
            print(f"{r['floor']:>5} {r['actual_untracked']:>7} {r['simulated_untracked']:>7}  {r['consumed_unknown']}")
        if mismatches:
            print("mismatches=" + ", ".join(str(r["floor"]) for r in mismatches))

    if args.strict and mismatches:
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
