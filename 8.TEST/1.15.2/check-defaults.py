#!/usr/bin/env python3
"""Static checks for the 1.15.2 default toggle and local prefs reset."""
from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]

EXPECTED_PREFS = {
    "feature_toggles": {
        "contribution_panel": False,
        "card_library_stats": True,
        "relic_stats": True,
        "unknown_room_odds": True,
        "shop_prices": True,
        "intent_state_machine": True,
        "potion_odds": True,
        "card_drop_odds": True,
    },
    "auto_cleanup": True,
    "use_my_data_only": False,
    "intent_panel_scale": 0.8,
    "contribution_panel_hotkey": "Ctrl+F8",
}

failures: list[str] = []


def check(name: str, condition: bool, detail: str = "") -> None:
    if condition:
        print(f"PASS {name}")
    else:
        print(f"FAIL {name}: {detail}")
        failures.append(name)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--prefs", type=Path, help="check this mod_prefs.json against defaults")
    args = parser.parse_args()

    toggles = (ROOT / "9.SRC/src/Config/FeatureToggles.cs").read_text(encoding="utf-8")
    match = re.search(r"public bool ContributionPanel \{ get; set; \} = (true|false);", toggles)
    check("source-contribution-default", bool(match), "ContributionPanel initializer not found")
    check(
        "source-contribution-false",
        bool(match) and match.group(1) == "false",
        f"actual={match.group(1) if match else 'missing'}",
    )

    config = (ROOT / "9.SRC/src/Config/ModConfig.cs").read_text(encoding="utf-8")
    version = re.search(r'public const string ModVersion = "([^"]+)";', config)
    check("source-version-1.15.2", bool(version) and version.group(1) == "1.15.2", str(version))
    load = re.search(r"public static void LoadOverrides\(\)\s*\{(.*?)\n    \}", config, re.S)
    check("load-overrides-exists", bool(load), "LoadOverrides body not found")
    check(
        "load-overrides-does-not-save",
        bool(load) and "SaveSettings" not in load.group(1),
        "LoadOverrides must not rewrite user preferences",
    )

    manifest = json.loads((ROOT / "9.SRC/manifest.json").read_text(encoding="utf-8"))
    check("manifest-version-1.15.2", manifest.get("version") == "1.15.2", str(manifest.get("version")))
    settings = json.loads((ROOT / "9.SRC/settings.cfg").read_text(encoding="utf-8"))
    check("settings-version-1.15.2", settings.get("version") == "1.15.2", str(settings.get("version")))

    descriptions = []
    core = (ROOT / "9.SRC/src/Config/Localization.cs").read_text(encoding="utf-8")
    descriptions.extend(re.findall(r'\["settings\.page_description"\]\s*=\s*"((?:[^"\\]|\\.)*)"', core))
    for path in sorted((ROOT / "9.SRC/src/Config").glob("Localization.*.cs")):
        text = path.read_text(encoding="utf-8")
        descriptions.extend(re.findall(r'\["settings\.page_description"\]\s*=\s*"((?:[^"\\]|\\.)*)"', text))
    check("settings-description-count-13", len(descriptions) == 13, f"actual={len(descriptions)}")
    check(
        "settings-description-no-language-list",
        all("12" not in text and ";" not in text for text in descriptions),
        "language count or list remains",
    )

    if args.prefs:
        actual = json.loads(args.prefs.read_text(encoding="utf-8"))
        check("prefs-exact-defaults", actual == EXPECTED_PREFS, json.dumps(actual, ensure_ascii=False))
        if actual != EXPECTED_PREFS:
            print("expected:", json.dumps(EXPECTED_PREFS, ensure_ascii=False, indent=2))

    print(f"RESULT {'PASS' if not failures else 'FAIL'} failures={len(failures)}")
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
