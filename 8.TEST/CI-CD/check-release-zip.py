#!/usr/bin/env python3
"""Check that the GitHub Release ZIP is directly installable as one mod folder."""

from __future__ import annotations

import argparse
import hashlib
import json
import sys
import zipfile
from pathlib import Path, PurePosixPath

ROOT = Path(__file__).resolve().parents[2]
SRC = ROOT / "9.SRC"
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
passes: list[str] = []
failures: list[str] = []


def ok(message: str) -> None:
    passes.append(message)
    print(f"PASS {message}")


def fail(message: str) -> None:
    failures.append(message)
    print(f"FAIL {message}")


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--output", help="release output directory; defaults to 10.OUTPUT/<version>")
    args = parser.parse_args()

    version = str(json.loads((SRC / "manifest.json").read_text(encoding="utf-8-sig"))["version"])
    output = Path(args.output) if args.output else ROOT / "10.OUTPUT" / version
    if not output.is_absolute():
        output = (ROOT / output).resolve()
    zip_path = output / f"{MOD_ID}-{version}.zip"

    if not zip_path.is_file():
        fail(f"missing release ZIP: {zip_path}")
        print(f"passes={len(passes)} failures={len(failures)}")
        return 1
    ok(f"release ZIP exists: {zip_path.name}")

    with zipfile.ZipFile(zip_path) as archive:
        names = archive.namelist()
        if len(names) == len(set(names)):
            ok("ZIP entries are unique")
        else:
            fail("ZIP contains duplicate entries")

        top_levels = {PurePosixPath(name).parts[0] for name in names if name}
        if top_levels == {MOD_ID}:
            ok(f"one top-level folder: {MOD_ID}/")
        else:
            fail(f"unexpected top-level entries: {sorted(top_levels)}")

        bad_paths = [name for name in names if PurePosixPath(name).is_absolute() or ".." in PurePosixPath(name).parts]
        if bad_paths:
            fail(f"unsafe ZIP paths: {bad_paths}")
        else:
            ok("ZIP paths are relative and contain no parent traversal")

        expected_entries = {f"{MOD_ID}/"} | {f"{MOD_ID}/{name}" for name in FILES}
        if set(names) == expected_entries:
            ok(f"ZIP contains one folder entry and exactly {len(FILES)} files")
        else:
            fail(f"ZIP entries differ from expected: extra={sorted(set(names) - expected_entries)} missing={sorted(expected_entries - set(names))}")

        broken = archive.testzip()
        if broken is None:
            ok("ZIP CRC check passed")
        else:
            fail(f"ZIP CRC check failed at {broken}")

        for name in FILES:
            entry = f"{MOD_ID}/{name}"
            local = output / name
            if entry not in names or not local.is_file():
                fail(f"cannot compare {entry}")
                continue
            packed = archive.read(entry)
            disk = local.read_bytes()
            if packed == disk:
                ok(f"ZIP member matches output file: {name} ({len(disk)} bytes)")
            else:
                fail(f"ZIP member differs from output file: {name} (zip {sha256(packed)} != disk {sha256(disk)})")

        readme_zh = archive.read(f"{MOD_ID}/README_ZH.md").decode("utf-8-sig")
        readme_en = archive.read(f"{MOD_ID}/README_EN.md").decode("utf-8-sig")
        if f"{MOD_ID}-{version}.zip" in readme_zh and "解压到游戏目录的 `mods/` 文件夹" in readme_zh and f"顶层 `{MOD_ID}/` 文件夹" in readme_zh:
            ok("Chinese README names the ZIP, mods folder, and top-level folder")
        else:
            fail("Chinese README does not match the ZIP installation flow")
        if f"{MOD_ID}-{version}.zip" in readme_en and "extract it into the game directory's `mods/` folder" in readme_en and f"top-level `{MOD_ID}/` folder" in readme_en:
            ok("English README names the ZIP, mods folder, and top-level folder")
        else:
            fail("English README does not match the ZIP installation flow")
        if "将 `sts2_statsthespire_local` 文件夹放入游戏目录的" not in readme_zh and "Place the `sts2_statsthespire_local` folder" not in readme_en:
            ok("obsolete folder-only installation wording is absent")
        else:
            fail("obsolete folder-only installation wording remains")

    for name in ("README_ZH.md", "README_EN.md"):
        if sha256((SRC / name).read_bytes()) == sha256((output / name).read_bytes()):
            ok(f"source README and output copy match: {name}")
        else:
            fail(f"source README and output copy differ: {name}")

    print()
    print(f"passes={len(passes)} failures={len(failures)}")
    return 0 if not failures else 1


if __name__ == "__main__":
    sys.exit(main())
