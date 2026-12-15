#!/usr/bin/env python3
"""逐文件核对并重写 TEST/TMP 登记表。

用法：
  python TOOLS/scripts/registry-audit.py            只核对，不写文件
  python TOOLS/scripts/registry-audit.py --write    写回登记表

规则来源：AGENTS.md「临时文件管理」「测试文件管理」。
TEST 全部逐文件登记；TMP 仅对工具批量生成、整目录克隆或整目录备份且文件数
达到门限的目录保留目录整体登记例外。旧于三个版本且「引用和复用=否」的 TMP
文件由清理步骤另行移入回收站，本脚本不删除任何文件。
"""

from __future__ import annotations

import argparse
import re
import sys
from collections import Counter
from datetime import datetime
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
TEST_REGS = [
    "8.TEST/001-测试文件登记.md",
    "8.TEST/002-测试文件登记.md",
    "8.TEST/003-测试文件登记.md",
    "8.TEST/004-测试文件登记.md",
    "8.TEST/TEST.md",
]
TMP_REGS = [
    "TMP/001-临时文件登记.md",
    "TMP/002-临时文件登记.md",
    "TMP/003-临时文件登记.md",
    "TMP/004-临时文件登记.md",
    "TMP/005-临时文件登记.md",
    "TMP/TMP.md",
]
VERSION_RE = re.compile(r"^## (\d+\.\d+\.\d+)$")
HEADER = "| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |"
SEP = "|---|---|---|---|---|---|"
DIR_EXCEPTION_MIN_FILES = 100

# 旧 TEST 中曾被自动标为「否」的探针/构建证据日志；经复核具有复用与证据价值。
TEST_REUSE_YES = {
    "1.17.1/logs/card-name-probe-build.log",
    "1.17.1/logs/card-name-probe-build2.log",
    "1.17.1/logs/card-name-probe-stdout.log",
    "1.17.1/logs/card-name-probe-stdout2.log",
    "1.17.0/logs/maxhp-probe-build.log",
    "1.17.0/logs/maxhp-probe-build2.log",
    "1.17.0/logs/help-probe-build.log",
    "1.17.0/logs/maxhp-probe-build3.log",
    "1.17.0/logs/all-languages-build.log",
}

# 新发现、旧于三个版本且不具备引用/复用价值的 TMP 文件：登记为「否」，随后清理。
TMP_REUSE_NO = {
    "0.1.0/ilspy-may.log",
    "1.4.2/build-shopfix-1.4.1-dup.log",
    "1.5.2/old-sha-replacements.txt",
    "1.5.2/oldlog-fork.txt",
    "1.5.2/oldlog-parent.txt",
    "1.10.0/check-release-precommit.log",
}

# 由旧登记合并行或通配行拆出的文件：逐项改用实际出生时间与实际文件大小。
FORCE_ACTUAL_METADATA = {
    "8.TEST/1.20.0/logs/v111-residual-risk-probe-run1.log",
    "8.TEST/1.20.0/logs/v111-residual-risk-probe-run2.log",
    "8.TEST/1.20.0/logs/v111-residual-risk-probe-run3.log",
    "8.TEST/1.20.0/logs/v111-residual-risk-probe-run4.log",
    "8.TEST/1.20.0/logs/v111-verify-version.log",
    "8.TEST/1.20.0/logs/v111-check-release.log",
    "8.TEST/1.20.0/logs/v111-check-help-legend.log",
    "8.TEST/1.20.0/logs/v111-check-summon-keys.log",
    "8.TEST/1.19.0/logs/summon-chart-probe-build.log",
    "8.TEST/1.19.0/logs/summon-chart-probe-stdout.log",
    "8.TEST/1.19.0/logs/build-v115-119.log",
    "8.TEST/1.19.0/logs/build-v111-119.log",
    "8.TEST/1.19.0/logs/verify-version-119.log",
    "8.TEST/1.19.0/logs/check-release-119.log",
    "8.TEST/1.19.0/logs/check-help-legend-119.log",
    "8.TEST/1.19.0/logs/verify-version-119-final.log",
    "8.TEST/1.19.0/logs/check-release-119-final.log",
    "8.TEST/1.19.0/logs/check-summon-keys-final.log",
    "8.TEST/1.18.0/logs/build-v115-first.log",
    "8.TEST/1.18.0/logs/build-v115-second.log",
    "TMP/0.1.0/ws-files.txt",
    "TMP/0.1.0/repo-files2.txt",
    "TMP/0.1.0/may-files.txt",
    "TMP/0.1.0/m-built.txt",
    "TMP/0.1.0/m-ws.txt",
    "TMP/1.10.0/autoslay-71401-retry-stdout.log",
    "TMP/1.10.0/autoslay-71401-retry.log",
    "TMP/1.10.0/autoslay-71401-full-stdout.log",
    "TMP/1.10.0/autoslay-71401-full.log",
    "TMP/1.20.0/registry-audit.log",
    "TMP/1.20.0/recycle-old-tmp.log",
}

TMP_EXPLICIT_PURPOSE = {
    "dll-files.txt": "May 预编译 DLL 文件清单；反编译范围对照（补登）",
    "repo-files.txt": "公开仓库源码文件清单（补登）",
    "repo-tree.json": "公开仓库目录结构快照（补登）",
    "repo-types-sorted.txt": "公开源码类型排序清单（补登）",
    "repo-types.txt": "公开源码类型清单（补登）",
    "ws-types-sorted.txt": "Workshop 程序集类型排序清单（补登）",
    "ilspy-may.log": "ilspycmd 对 5 月预编译 DLL 的反编译工具日志（补登）",
    "build-shopfix-1.4.1-dup.log": "1.4.2 商店修复失败构建日志；重复 AssemblyInfo（补登）",
    "old-sha-replacements.txt": "仓库历史重写时的旧提交 SHA 替换记录（补登）",
    "oldlog-fork.txt": "旧 fork 地址探测输出（补登）",
    "oldlog-parent.txt": "父仓库历史构建日志（补登）",
    "check-release-precommit.log": "1.10.0 提交前发布门禁日志（补登）",
    "registry-audit.log": "TEST/TMP 登记表逐文件核对输出；旧卷补登、目录展开与例外清单（补登）",
    "recycle-old-tmp.log": "按用户批准清理旧 TMP 文件的回收站操作输出；22 项目标、82 个文件（补登）",
    "recycle-old-tmp-bin-check.log": "回收站复核：按 22 个目标名称查询到 22 项（补登）",
    "registry-audit.cpython-314.pyc": "registry-audit.py 调试导入时生成的 Python 字节码缓存（补登）",
}

# 已确认的登记笔误：文件从未落盘，按已清理回填清理标记并注明。
STALE_MARK_CLEANED = {
    ("8.TEST", "1.5.2", "regressionprobe2-game.log"): "原登记文件未落盘；补登清理标记",
}


def rel_norm(kind: str, version: str, name: str) -> str:
    prefixes = (
        f"{kind}/{version}/",
        f"{'TEST' if kind == '8.TEST' else 'TMP'}/{version}/",
        "TMP/",
        "./",
    )
    for prefix in prefixes:
        if name.startswith(prefix):
            name = name[len(prefix) :]
    return name


def fmt_time(path: Path) -> str:
    st = path.stat()
    ts = getattr(st, "st_birthtime", st.st_ctime)
    return datetime.fromtimestamp(ts).strftime("%Y-%m-%d %H:%M")


def fmt_size(path: Path) -> str:
    kb = path.stat().st_size / 1024
    if kb < 10:
        return f"{kb:.1f}"
    return str(int(round(kb)))


def parse_rows(path: Path, kind: str):
    lines = path.read_text(encoding="utf-8").splitlines()
    sections = []
    i = 0
    while i < len(lines):
        m = VERSION_RE.match(lines[i])
        if not m:
            i += 1
            continue
        version = m.group(1)
        j = i + 1
        while j < len(lines):
            if lines[j].startswith("## "):
                break
            if lines[j].startswith("| 文件名") or lines[j].startswith("| 文件 |"):
                hdr = j
                k = j + 2
                raw_rows = []
                while k < len(lines) and lines[k].startswith("|"):
                    raw_rows.append((k + 1, lines[k]))
                    k += 1
                sections.append((version, hdr, k, raw_rows))
                i = k
                break
            j += 1
        else:
            i += 1
    return lines, sections


def parse_row(lineno: int, line: str):
    cells = [c.strip() for c in line.strip().strip("|").split("|")]
    if len(cells) > 6:
        # 1.19.0 help-probe-stdout.log 行曾误粘两列；保留前六列的真实数据。
        cells = cells[:6]
    if len(cells) != 6:
        raise ValueError(f"line {lineno}: expected 6 cells, got {len(cells)}: {line[:160]}")
    names = re.findall(r"`([^`]+)`", cells[0])
    if not names:
        raise ValueError(f"line {lineno}: no backticked filename: {line[:160]}")
    return {
        "names": names,
        "time": cells[1],
        "clean": cells[2],
        "size": cells[3],
        "purpose": cells[4],
        "reuse": cells[5],
        "lineno": lineno,
    }


def clean_dir_purpose(purpose: str) -> str:
    purpose = re.sub(r"[；;]\s*目录整体登记(?:（[^）]*）)?", "", purpose)
    purpose = re.sub(r"（目录整体登记[^）]*）", "", purpose)
    purpose = re.sub(r"目录整体登记(?:（[^）]*）)?", "", purpose)
    purpose = purpose.replace("；；", "；").replace(";;", ";").strip("；; ")
    return purpose


def test_missing_purpose(version: str, rel: str) -> str:
    first = rel.split("/")[0]
    fn = rel.rsplit("/", 1)[-1]
    low = fn.lower()
    if "/bin/" in f"/{rel}" or "/obj/" in f"/{rel}":
        if first == "AutoSlayGate":
            return f"{first} 测试门构建产物（补登）"
        return f"{first} 探针构建产物（补登）"
    if "check-release" in low:
        return f"{version} 发布门禁日志（补登）"
    if "verify-version" in low:
        return f"{version} 版本一致性检查日志（补登）"
    if low.startswith("build-") or "-build" in low:
        return f"{version} 构建日志（补登）"
    if any(k in low for k in ("probe", "stdout", "console")) or low.endswith("-game.log"):
        return f"{version} 探针或测试运行日志（补登）"
    if low.endswith(".log"):
        return f"{version} 测试日志（补登）"
    return f"{version} 测试文件（补登）"


def tmp_missing_purpose(version: str, rel: str) -> str:
    fn = rel.rsplit("/", 1)[-1]
    low = fn.lower()
    if fn in TMP_EXPLICIT_PURPOSE:
        return TMP_EXPLICIT_PURPOSE[fn]
    if rel.startswith("audit-build-"):
        return "1.9.4 独立审计用 Release 构建输出（补登）"
    if rel.startswith("audit-install-backup/"):
        return "1.9.4 审计前安装目录备份（补登）"
    if rel.startswith("audit-probe-build/"):
        return "1.9.4 独立审计用 RetentionProbe 构建产物（补登）"
    if rel.startswith("removed-audit-probe"):
        return "从游戏移出的 1.9.4 独立审计探针部署副本（补登）"
    if rel.startswith("autoslay-71401-full"):
        if low.endswith("-stdout.log"):
            return "v0.114.0 完整 AutoSlayer 标准输出；victory、3/3 幕、49 层（补登）"
        return "v0.114.0 完整 AutoSlayer 游戏日志（补登）"
    if rel.startswith("autoslay-71401-retry"):
        if low.endswith("-stdout.log"):
            return "v0.114.0 AutoSlayer 复跑标准输出；300 秒到第 2 幕 Boss（补登）"
        return "v0.114.0 AutoSlayer 复跑游戏日志（补登）"
    if re.match(r"build-v(111|113|114)(-final)?\.log$", fn):
        return f"1.10.0 {fn.split('.')[0]} Release 构建日志（补登）"
    if rel.startswith("build-v111/") or rel.startswith("build-v113/") or rel.startswith("build-v114/"):
        return f"1.10.0 {rel.split('/')[0]} 构建输出 DLL（补登）"
    if rel.startswith("install-2026-11-27/"):
        return "1.10.0 安装前备份文件（补登）"
    if rel.startswith("removed-test-install/"):
        return "从游戏测试目录移出的 1.10.0 测试安装副本（补登）"
    if version == "1.11.0" and rel.startswith("build-v") and low.endswith(".dll"):
        return f"1.11.0 {rel.split('/')[0]} 构建输出 DLL（补登）"
    if rel.startswith("oracle-package/"):
        return "1.13.2 事件流 Oracle 测试包文件（补登）"
    if rel.startswith("oracle-test-backup/"):
        return "1.13.2 事件流 Oracle 测试前备份（补登）"
    if rel.startswith("v113-build-"):
        return f"v0.113.1 {rel.split('/')[0].replace('v113-build-', '')} 构建产物（补登）"
    if low.endswith(".log"):
        return f"{version} 历史构建或测试日志（补登）"
    if low.endswith((".dll", ".pdb", ".json", ".deps.json")):
        return f"{version} 历史构建或备份文件（补登）"
    return f"{version} 历史临时文件（补登）"


def is_dir_exception(kind: str, version: str, rel_dir: str, files: list[str]) -> bool:
    if kind != "TMP":
        return False
    return len(files) >= DIR_EXCEPTION_MIN_FILES


def rewrite_registry(reg_rel: str, kind: str, write: bool, report: dict):
    reg_path = ROOT / reg_rel
    lines, sections = parse_rows(reg_path, kind)
    actual_base = ROOT / kind
    replaced: list[tuple[int, int, list[str]]] = []

    for version, hdr, end, raw_rows in sections:
        existing = [parse_row(lineno, line) for lineno, line in raw_rows]
        vdir = actual_base / version
        files = sorted(
            p.relative_to(vdir).as_posix() for p in vdir.rglob("*") if p.is_file()
        )
        file_set = set(files)
        file_paths = {f: vdir / f for f in files}

        # 解析每个名称到相对路径；多名称行内后续短名按前者目录解析。
        normalized = []
        exact_targets = set()
        for row in existing:
            row_targets = []
            base_dir = ""
            prev_rel = ""
            for raw_name in row["names"]:
                nn = rel_norm(kind, version, raw_name)
                if nn.endswith("/"):
                    row_targets.append(("dir", nn, raw_name))
                    base_dir = nn
                    prev_rel = ""
                elif "*" in nn:
                    import fnmatch

                    matches = sorted(f for f in files if fnmatch.fnmatch(f, nn))
                    for m in matches:
                        row_targets.append(("file", m, m))
                    base_dir = nn.rsplit("/", 1)[0] + "/" if "/" in nn else ""
                    prev_rel = matches[-1] if matches else ""
                else:
                    candidate = nn
                    if candidate not in file_set and "/" not in nn and base_dir:
                        alt = base_dir + nn
                        if alt in file_set:
                            candidate = alt
                        else:
                            # 合并行用同一前缀的短名，例如 `...run1.log`、`run2.log`。
                            import os

                            suffix_matches = [
                                f
                                for f in files
                                if f.startswith(base_dir)
                                and "/" not in f[len(base_dir) :]
                                and f.endswith(nn)
                            ]
                            if suffix_matches:
                                candidate = max(
                                    suffix_matches,
                                    key=lambda f: len(os.path.commonprefix([f, prev_rel])),
                                )
                    row_targets.append(("file", candidate, raw_name))
                    exact_targets.add(candidate)
                    if "/" in candidate:
                        base_dir = candidate.rsplit("/", 1)[0] + "/"
                    if candidate in file_set:
                        prev_rel = candidate
            normalized.append(row_targets)

        out_rows = []
        covered = set()
        stale_unclean = []

        def emit_file_row(rel: str, *, display=None, purpose=None, reuse=None, clean="否"):
            if rel in covered:
                return
            p = file_paths[rel]
            display = display or rel
            out_rows.append(
                f"| `{display}` | {fmt_time(p)} | {clean} | {fmt_size(p)} | {purpose} | {reuse} |"
            )
            covered.add(rel)

        def emit_exact_row(row, display, rel):
            clean = row["clean"]
            reuse = row["reuse"]
            purpose = row["purpose"]
            key = f"{version}/{rel}"
            if kind == "8.TEST" and reuse == "否" and key in TEST_REUSE_YES:
                reuse = "是"
                if "可复用" not in purpose:
                    purpose = purpose.replace("（补登）", "") + "；探针/构建证据日志，可复用复核"
            aggregated = len(row["names"]) > 1 or any("*" in n for n in row["names"])
            if aggregated or f"{kind}/{key}" in FORCE_ACTUAL_METADATA:
                p = file_paths[rel]
                time_text = fmt_time(p)
                size_text = fmt_size(p)
            else:
                time_text = row["time"]
                size_text = row["size"]
            out_rows.append(
                f"| `{display}` | {time_text} | {clean} | {size_text} | {purpose} | {reuse} |"
            )
            covered.add(rel)

        for row, targets in zip(existing, normalized):
            for kind_t, target, raw_name in targets:
                if kind_t == "dir":
                    rel_dir = target.rstrip("/")
                    prefix = rel_dir + "/"
                    subfiles = [f for f in files if f.startswith(prefix)]
                    if not subfiles:
                        # 清理后的历史目录或空目录：保留单条记录。
                        if row["clean"] == "是" or not any(
                            k.startswith(prefix) for k in file_set
                        ):
                            out_rows.append(
                                f"| `{raw_name}` | {row['time']} | {row['clean']} | {row['size']} | {row['purpose']} | {row['reuse']} |"
                            )
                        continue
                    if row["clean"] == "是":
                        # 不应出现：已清理目录仍在磁盘上。
                        stale_unclean.append((version, raw_name, "cleaned-dir-exists"))
                    if is_dir_exception(kind, version, rel_dir, subfiles):
                        if not any(k.startswith(prefix) for k in covered):
                            out_rows.append(
                                f"| `{raw_name}` | {row['time']} | {row['clean']} | {row['size']} | {row['purpose']} | {row['reuse']} |"
                            )
                        covered.update(subfiles)
                        report["dir_exceptions"].append(
                            (kind, version, rel_dir, len(subfiles), row["purpose"])
                        )
                        continue
                    base_purpose = clean_dir_purpose(row["purpose"])
                    for f in subfiles:
                        if f in exact_targets and f not in covered:
                            # 留给更具体的单文件登记行。
                            continue
                        emit_file_row(
                            f,
                            display=f,
                            purpose=base_purpose,
                            reuse=row["reuse"],
                            clean=row["clean"],
                        )
                else:
                    rel = target
                    if rel in file_set:
                        if kind == "8.TEST" and rel in covered:
                            continue
                        if rel in covered:
                            continue
                        emit_exact_row(row, raw_name if "/" in raw_name else rel, rel)
                    else:
                        if row["clean"] == "是":
                            # 已清理的历史条目，保留原样。
                            out_rows.append(
                                f"| `{raw_name}` | {row['time']} | {row['clean']} | {row['size']} | {row['purpose']} | {row['reuse']} |"
                            )
                        else:
                            stale_unclean.append((version, raw_name, rel))

        # 处理已知笔误与错置重复行。
        resolved_stale = []
        for item in stale_unclean:
            version, raw_name, rel = item
            if rel in ("cleaned-dir-exists",):
                resolved_stale.append(item)
                continue
            key = (kind, version, rel)
            if key in STALE_MARK_CLEANED:
                # 查找原始行，保留元数据并改为已清理。
                for row in existing:
                    if row["names"] == [raw_name]:
                        note = STALE_MARK_CLEANED[key]
                        purpose = row["purpose"]
                        if note not in purpose:
                            purpose = f"{purpose}；{note}"
                        out_rows.append(
                            f"| `{raw_name}` | {row['time']} | 是 | {row['size']} | {purpose} | {row['reuse']} |"
                        )
                        break
                continue
            # 同名文件已在别的版本登记：当前行是错置重复，不保留。
            same = [
                p
                for p in actual_base.glob(f"*/{rel.rsplit('/', 1)[-1]}")
                if p.is_file()
            ]
            if same and version not in {p.parent.name for p in same}:
                report["dropped_misplaced"].append((kind, version, raw_name, rel))
                continue
            resolved_stale.append(item)
        if resolved_stale:
            report["stale_unclean"].extend((kind, *x) for x in resolved_stale)

        # 追加实际存在但未被任何登记行覆盖的文件。
        for rel in files:
            if rel in covered:
                continue
            if kind == "8.TEST":
                purpose = test_missing_purpose(version, rel)
            else:
                purpose = tmp_missing_purpose(version, rel)
            key = f"{version}/{rel}"
            reuse = "否" if (kind == "TMP" and key in TMP_REUSE_NO) else "是"
            p = file_paths[rel]
            out_rows.append(
                f"| `{rel}` | {fmt_time(p)} | 否 | {fmt_size(p)} | {purpose} | {reuse} |"
            )
            covered.add(rel)
            report["added"].append((kind, version, rel, purpose, reuse))

        # 最终覆盖检查。
        missing = sorted(file_set - covered)
        if missing:
            report["uncovered"].extend((kind, version, m) for m in missing)

        replaced.append((hdr, end, [HEADER, SEP] + out_rows))

    if write:
        for hdr, end, new_block in sorted(replaced, reverse=True):
            lines[hdr:end] = new_block
        reg_path.write_text("\r\n".join(lines) + "\r\n", encoding="utf-8", newline="")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("--write", action="store_true", help="写回登记表")
    args = ap.parse_args()
    report = {
        "dir_exceptions": [],
        "added": [],
        "stale_unclean": [],
        "dropped_misplaced": [],
        "uncovered": [],
    }
    for reg in TEST_REGS:
        rewrite_registry(reg, "8.TEST", args.write, report)
    for reg in TMP_REGS:
        rewrite_registry(reg, "TMP", args.write, report)

    print("added rows:", len(report["added"]))
    for row in report["added"]:
        print("  ADD", *row[:3], f"reuse={row[4]} | {row[3]}")
    print("\ndirectory exceptions:", len(report["dir_exceptions"]))
    for kind, version, rel, count, purpose in report["dir_exceptions"]:
        print(f"  {kind} {version} {rel}/ files={count} | {purpose[:70]}")
    print("\ndropped misplaced rows:", len(report["dropped_misplaced"]))
    for row in report["dropped_misplaced"]:
        print("  DROP", *row)
    print("\nstale unclean rows:", len(report["stale_unclean"]))
    for row in report["stale_unclean"]:
        print("  STALE", *row)
    print("\nuncovered actual files:", len(report["uncovered"]))
    for row in report["uncovered"]:
        print("  UNCOVERED", *row)
    if args.write:
        print("\nwritten.")
    else:
        print("\ndry-run only; pass --write to apply.")
    return 1 if report["uncovered"] or report["stale_unclean"] else 0


if __name__ == "__main__":
    sys.exit(main())
