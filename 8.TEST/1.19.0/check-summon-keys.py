import re
import sys
from pathlib import Path

root = Path(__file__).resolve().parents[2]
config = root / "9.SRC" / "src" / "Config"
files = sorted(config.glob("Localization*.cs"))
required = {"chart.summon", "contrib.help_summon"}
failed = 0
for path in files:
    text = path.read_text(encoding="utf-8")
    keys = set(re.findall(r'\["([^"]+)"\]\s*=', text))
    missing = sorted(required - keys)
    status = "PASS" if not missing else "FAIL"
    print(f"{status} {path.name} missing={missing}")
    if missing:
        failed += 1

panel = (root / "9.SRC" / "src" / "UI" / "ContributionPanel.cs").read_text(encoding="utf-8")
wired = 'L.Get("contrib.help_summon")' in panel
print(f"{'PASS' if wired else 'FAIL'} help-panel-wiring")
if not wired:
    failed += 1

print(f"files={len(files)} required={sorted(required)} failures={failed}")
sys.exit(0 if failed == 0 else 1)
