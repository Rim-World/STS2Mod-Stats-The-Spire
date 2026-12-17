#!/usr/bin/env python3
"""Build the GitHub Release ZIP for one output directory.

The archive has one top-level directory, sts2_statsthespire_local/. It holds
the seven files that the add-on must contain in the game's mods folder.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
import time
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
MOD_ID = "sts2_statsthespire_local"
FILES = (
    "manifest.json",
    "settings.cfg",
    "sts2_statsthespire_local.dll",
    "sts2_statsthespire_local.pck",
    "README_ZH.md",
    "README_EN.md",
    "LICENSE",
)


def main() -> int:
    source_manifest = ROOT / "9.SRC" / "manifest.json"
    version = str(json.loads(source_manifest.read_text(encoding="utf-8-sig"))["version"])

    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", default=str(ROOT / "10.OUTPUT" / version))
    parser.add_argument(
        "--timestamp",
        help="ZIP local time in YYYY-MM-DD HH:MM:SS form; defaults to the newest input mtime",
    )
    args = parser.parse_args()

    output = Path(args.output)
    if not output.is_absolute():
        output = (ROOT / output).resolve()
    if output.name != version:
        print(f"output directory {output.name!r} does not match manifest version {version}")
        return 1

    missing = [name for name in FILES if not (output / name).is_file()]
    if missing:
        print("missing output files: " + ", ".join(missing))
        return 1

    output_manifest = json.loads((output / "manifest.json").read_text(encoding="utf-8-sig"))
    if str(output_manifest.get("version")) != version:
        print("output manifest version does not match the source manifest")
        return 1

    if args.timestamp:
        try:
            date_time = time.strptime(args.timestamp, "%Y-%m-%d %H:%M:%S")[:6]
        except ValueError:
            print("timestamp must use YYYY-MM-DD HH:MM:SS")
            return 1
    else:
        newest = max((output / name).stat().st_mtime for name in FILES)
        date_time = time.localtime(newest)[:6]

    zip_path = output / f"{MOD_ID}-{version}.zip"
    entries = [f"{MOD_ID}/"] + [f"{MOD_ID}/{name}" for name in FILES]
    with zipfile.ZipFile(zip_path, "w", allowZip64=False) as archive:
        directory = zipfile.ZipInfo(entries[0], date_time=date_time)
        directory.create_system = 3
        directory.external_attr = 0o040755 << 16
        archive.writestr(directory, b"")
        for entry, name in zip(entries[1:], FILES):
            info = zipfile.ZipInfo(entry, date_time=date_time)
            info.create_system = 3
            info.external_attr = 0o100644 << 16
            info.compress_type = zipfile.ZIP_DEFLATED
            archive.writestr(info, (output / name).read_bytes(), compress_type=zipfile.ZIP_DEFLATED, compresslevel=9)

    digest = hashlib.sha256(zip_path.read_bytes()).hexdigest()
    print(f"wrote {zip_path.relative_to(ROOT)}")
    print(f"size={zip_path.stat().st_size} sha256={digest}")
    print(f"entries={len(entries)} (1 directory + {len(FILES)} files)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
