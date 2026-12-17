# 自写脚本登记

本目录只收录本轮自写的独立维护脚本。脚本仅操作项目内明确列出的路径，不写系统环境变量。

| 放入时间 | 文件 | 用途 | 依赖 | 入口与说明 |
|---|---|---|---|---|
| 2026-12-15 | `registry-audit.py` | 逐文件核对 TEST/TMP 登记；补漏登、拆分合并行、展开目录登记并列出 TMP 批量目录例外 | Python 3（仅标准库） | `python TOOLS/scripts/registry-audit.py` 只核对；加 `--write` 重写六份登记表。不会删除文件。 |
| 2026-12-15 | `recycle-old-tmp.ps1` | 把 085-R 第 5 节第 4 项的旧 TMP 文件送入回收站 | Windows PowerShell、Microsoft.VisualBasic | 固定 22 项清单，运行前校验路径位于 `TMP/` 内且不是 reparse point；已执行一次，保留脚本供复核。 |
| 2026-12-17 | `package-release-zip.py` | 从 `10.OUTPUT/<version>/` 生成 GitHub Release ZIP：唯一顶层 `sts2_statsthespire_local/`，7 个文件，ZIP_DEFLATED | Python 3（仅标准库） | `python TOOLS/scripts/package-release-zip.py --timestamp "2026-12-17 19:00:00"`；只写 `10.OUTPUT/<version>/sts2_statsthespire_local-<version>.zip`。 |

说明：脚本运行记录在 `TMP/1.20.0/registry-audit.log`、`TMP/1.20.0/recycle-old-tmp.log`；这些记录在 `TMP.md` 的 1.20.0 表中登记。本次新增的 `package-release-zip.py` 运行记录在 `TMP/1.20.0/release-fix/package-release-zip.log`。
