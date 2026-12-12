#!/usr/bin/env python3
"""Static gate: contribution help legend covers every bar colour and every UI language."""
from __future__ import annotations

import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
CHART = ROOT / "9.SRC/src/UI/ContributionChart.cs"
PANEL = ROOT / "9.SRC/src/UI/ContributionPanel.cs"
LOC_DIR = ROOT / "9.SRC/src/Config"

REQUIRED_KEYS = {
    "contrib.help_color_card",
    "contrib.help_color_relic",
    "contrib.help_color_potion",
    "contrib.help_color_pet",
    "contrib.help_color_modifier",
    "contrib.help_color_attributed",
    "contrib.help_color_buff",
    "contrib.help_color_mitigate",
    "contrib.help_color_strdown",
    "contrib.help_color_self",
    "contrib.help_color_pet_waste",
    "contrib.help_color_upgrade",
    "contrib.help_color_star",
    "contrib.help_color_heal",
    "contrib.help_color_sub",
}
REQUIRED_METRIC_KEYS = {"contrib.help_upgrade", "contrib.help_sub", "contrib.help_max_hp"}

EXPECTED_BAR_COLORS = {
    "CardBarColor",
    "RelicBarColor",
    "PotionBarColor",
    "PetBarColor",
    "PetWasteBarColor",
    "AttrBarColor",
    "ModifierBarColor",
    "MitigateBarColor",
    "StrReduceBarColor",
    "StarBarColor",
    "SelfDmgBarColor",
    "HealBarColor",
    "UpgradeBarColor",
    "SubBarColor",
}


def fail(message: str) -> None:
    print(f"FAIL {message}")
    raise SystemExit(1)


def main() -> int:
    chart = CHART.read_text(encoding="utf-8")
    panel = PANEL.read_text(encoding="utf-8")

    bar_colors = set(re.findall(r"internal static readonly Color (\w+)", chart))
    if bar_colors != EXPECTED_BAR_COLORS:
        fail(f"bar palette changed: missing={sorted(EXPECTED_BAR_COLORS - bar_colors)} extra={sorted(bar_colors - EXPECTED_BAR_COLORS)}")

    legend_block = re.search(r"HelpLegend\s*=\s*\{(.*?)\};", chart, re.S)
    if not legend_block:
        fail("HelpLegend array not found")
    legend_entries = re.findall(r"\((\w+),\s*\"(contrib\.help_color_[^\"]+)\"\)", legend_block.group(1))
    legend_colors = {color for color, _ in legend_entries}
    legend_keys = {key for _, key in legend_entries}
    if legend_colors != EXPECTED_BAR_COLORS:
        fail(f"legend colours mismatch: missing={sorted(EXPECTED_BAR_COLORS - legend_colors)} extra={sorted(legend_colors - EXPECTED_BAR_COLORS)}")
    if legend_keys != REQUIRED_KEYS:
        fail(f"legend keys mismatch: missing={sorted(REQUIRED_KEYS - legend_keys)} extra={sorted(legend_keys - REQUIRED_KEYS)}")
    if len(legend_entries) != len(REQUIRED_KEYS):
        fail(f"legend duplicate rows: entries={len(legend_entries)} keys={len(REQUIRED_KEYS)}")

    if "ContributionChart.HelpLegend" not in panel:
        fail("help panel does not render ContributionChart.HelpLegend")
    if "NewColorRow(new Color" in panel:
        fail("help panel still has hardcoded colour rows")
    for key in sorted(REQUIRED_METRIC_KEYS):
        if f'L.Get("{key}")' not in panel:
            fail(f"help panel missing metric key {key}")

    loc_files = sorted(LOC_DIR.glob("Localization*.cs"))
    if len(loc_files) != 12:
        fail(f"expected 12 localization files, found {len(loc_files)}")
    for path in loc_files:
        text = path.read_text(encoding="utf-8")
        keys = re.findall(r'\["([^"]+)"\]\s*=', text)
        expected = 2 if path.name == "Localization.cs" else 1
        for key in sorted(REQUIRED_KEYS | REQUIRED_METRIC_KEYS):
            count = keys.count(key)
            if count != expected:
                fail(f"{path.name}: {key} count={count}, expected={expected}")

    print(f"PASS legend_rows={len(legend_entries)} bar_colors={len(bar_colors)} languages=13")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
