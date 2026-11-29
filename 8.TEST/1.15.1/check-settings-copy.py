#!/usr/bin/env python3
"""1.15.1 static check: settings description and contribution-panel default."""
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[2]
CONFIG = ROOT / "9.SRC" / "src" / "Config"

DESCRIPTION_RE = re.compile(
    r'^\s*\["settings\.page_description"\]\s*=\s*"(.*)",\s*$', re.M
)

SUFFIXES = [
    "Restart the game after changing the language.",
    "更改游戏语言后请重启游戏。",
    "Starte das Spiel neu, nachdem du die Sprache geändert hast.",
    "Reinicia el juego después de cambiar el idioma.",
    "Redémarrez le jeu après avoir changé de langue.",
    "Mulai ulang game setelah mengganti bahasa.",
    "Riavvia il gioco dopo aver cambiato la lingua.",
    "言語を変更した後はゲームを再起動してください。",
    "언어를 변경한 후에는 게임을 다시 시작하세요.",
    "Po zmianie języka uruchom grę ponownie.",
    "Reinicie o jogo após alterar o idioma.",
    "После смены языка перезапустите игру.",
    "Reinicia el juego tras cambiar el idioma.",
]

failures: list[str] = []
values: list[tuple[str, str]] = []

for path in sorted(CONFIG.glob("Localization*.cs")):
    text = path.read_text(encoding="utf-8")
    for match in DESCRIPTION_RE.finditer(text):
        values.append((path.name, match.group(1)))

print(f"description-entries={len(values)}")
if len(values) != 13:
    failures.append(f"expected 13 description entries, got {len(values)}")

for name, value in values:
    if "12" in value:
        failures.append(f"{name}: still contains '12'")
    if ";" in value:
        failures.append(f"{name}: still contains a semicolon list")
    if not any(value.endswith(suffix) for suffix in SUFFIXES):
        failures.append(f"{name}: restart suffix missing")

feature = (CONFIG / "FeatureToggles.cs").read_text(encoding="utf-8")
default_line = "public bool ContributionPanel { get; set; } = true;"
if default_line not in feature:
    failures.append("ContributionPanel default is not true")

for name, value in values:
    print(f"{name}: len={len(value)} tail={value[-50:]}")

if failures:
    print("RESULT FAIL")
    for failure in failures:
        print(f"FAIL {failure}")
    sys.exit(1)

print("RESULT PASS")
