# TEST 测试文件登记

本文件登记开发过程中的测试工具、日志与测试数据。版本目录为 `8.TEST/<version>/`。

分卷：`001-测试文件登记.md`（1.4.0 至 1.6.1）、`002-测试文件登记.md`（1.7.0 至 1.9.1）、`003-测试文件登记.md`（1.9.2 至 1.13.1）。本文件为最新分卷（1.13.2 至 1.20.0）。

## 1.20.0

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `ReviewFixProbe/` | 2026-12-15 02:57 | 否 | 285 | 1.20.0 定向探针：手抽数值修正、召唤来源/边界/多来源、共享显示视图、自动补丁诊断；目录整体登记；最终 `pass=70 fail=0` | 是 |
| `logs/build-v115-final.log` | 2026-12-15 04:14 | 否 | 4 | 最终 DLL 的 v0.115.0 Release 构建日志；0 错误、7 个既有警告、856,576 字节 | 是 |
| `logs/build-v111-final.log` | 2026-12-15 04:14 | 否 | 5 | 最终 DLL 的 v0.111.1 独立构建日志；0 错误、7 个既有警告、SHA-256 与 v0.115.0 一致 | 是 |
| `logs/probe-run1.log` | 2026-12-15 03:05 | 否 | 7 | 首次无头启动；缺 Steam AppID 导致初始化失败，未运行探针 | 否 |
| `logs/probe-run2.log` | 2026-12-15 03:03 | 否 | 8575 | 首轮探针 `pass=58 fail=0`；含 49k 条重复继承缺口日志，后续已优化 | 是 |
| `logs/probe-run3.log` | 2026-12-15 03:07 | 否 | 705 | 第二轮探针；复活同步完成导致早期记录断言无效，`pass=59 fail=2` | 是 |
| `logs/probe-run4.log` | 2026-12-15 03:12 | 否 | 707 | 第三轮探针；`OstySummonPatch` finalizer 缺目标导致整类未安装，召唤全 0 | 是 |
| `logs/probe-run5.log` | 2026-12-15 03:15 | 否 | 708 | 第四轮探针；finalizer 仍失败，确认需显式 `[HarmonyPatch]` 目标 | 是 |
| `logs/probe-run6.log` | 2026-12-15 03:17 | 否 | 707 | 最终 v0.115.0 探针；`RESULT PASS pass=70 fail=0`；33 个手抽 override、404 个第三方 hook、0 失败、1 个共享补丁、6 个继承缺口 | 是 |
| `logs/probe-run7-energy-fix.log` | 2026-12-15 03:49 | 否 | 521 | 恢复能量归因后首次重跑；与独立子代理 HelpProbe 重叠被提前退出，无 ReviewFixProbe RESULT | 否 |
| `logs/probe-run8-energy-fix.log` | 2026-12-15 03:55 | 否 | 712 | 恢复能量归因后重跑；AutoSlay 启动抖动，停在主菜单，`Room type not assigned`、EXIT=1 | 否 |
| `logs/probe-run9-energy-fix.log` | 2026-12-15 03:58 | 否 | 702 | seed 71402 的 Standard 随机选到 Hermit，Ancient 事件前 `Room type not assigned`；非补丁断言失败 | 否 |
| `logs/probe-run10-final.log` | 2026-12-15 04:09 | 否 | 685 | 最终 DLL 首次重跑；停在 Defect 选人界面（`Parameter "t" is null`），无断言、无 RESULT，判为无效运行 | 否 |
| `logs/probe-run11-final.log` | 2026-12-15 04:14 | 否 | 574 | 最终 DLL（`dd7a412b…`）重跑成功；`RESULT PASS pass=70 fail=0`、EXIT=0；404/404、33/33、0 失败、1 共享补丁、6 继承缺口 | 是 |
| `logs/fullrun-71401-120.log` | 2026-12-15 03:19 | 否 | 543 | 未部署 AutoSlay 门时启动；停留在主菜单，未开始跑局；保留为启动故障证据 | 否 |
| `logs/fullrun-71401-120-final.log` | 2026-12-15 03:28 | 否 | 1266 | 最终 v0.115.0 完整 AutoSlayer 种子 71401；部署 1.20.0 与 AutoSlay 门；`outcome=victory, Defect, act=3/3, floor=49`、`Run completed successfully`、`EXIT=0`；无本 Mod 未处理异常；自动补丁 `404/404`、`33/33`、1 共享、6 继承缺口 | 是 |
| `logs/fullrun-71401-120-final2.log` | 2026-12-15 04:17 | 否 | 518 | 恢复能量归因后的首次完整跑局尝试；停在 Loadout 启动预加载，无 AutoSlay 开始与退出码；判为游戏加载卡死，无效运行（对应快照已由 final3 替代） | 否 |
| `logs/fullrun-71401-120-final3.log` | 2026-12-15 04:23 | 否 | 1271 | 最终 DLL（`dd7a412b…`）完整 AutoSlayer 种子 71401：`outcome=victory, Defect, act=3/3, floor=49`、`victory=True`、`Run completed successfully`、`EXIT=0`；无未处理异常；404/404、33/33、0 失败、1 共享、6 继承缺口 | 是 |
| `IndepAuditProbe-v111/` | 2026-12-15 05:04 | 否 | 225 | v0.111.1 适配的独立审计探针副本：仅 Ennui 缺失改 SKIP、结果增加 skip；原始独立探针保留在 `TMP`；最终 `pass=19 fail=0 skip=1` | 是 |
| `ResidualRiskProbe/` | 2026-12-15 05:21 | 否 | 241 | 三条残余限制定向探针：真实 override 形态、6 个继承缺口所属类型、分数上整公式；最终 run5 `pass=35 fail=0 skip=1` | 是 |
| `ResidualRiskProbe.Synthetic/` | 2026-12-15 05:15 | 否 | 128 | 伴随程序集中的合成 `AbstractModel` 形态（直接/抽象基类/泛型）；启动后加载，避免干扰游戏模型发现 | 是 |
| `logs/v111-load-baseline.log` | 2026-12-15 04:51 | 否 | 511 | v0.111.1 基线无头加载；主 Mod 初始化成功、profile 就绪、历史 263/263；80 秒超时到达主菜单，EXIT=124 | 是 |
| `logs/v111-reviewfixprobe-build.log` | 2026-12-15 04:57 | 否 | 1 | 适配 v111 的 `ReviewFixProbe` 重建日志；0 错误、1 个探针既有可空警告 | 是 |
| `logs/v111-reviewfixprobe-run1.log` | 2026-12-15 04:55 | 否 | 534 | v0.111.1 首轮；`pass=60 fail=5`，5 项均为 Silent 起始遗物 +2 与 Downfall 未加载的测试假设问题；保留为适配依据 | 是 |
| `logs/v111-reviewfixprobe-run2.log` | 2026-12-15 04:59 | 否 | 630 | v0.111.1 归一化后；`RESULT PASS pass=64 fail=0`、4 SKIP、EXIT=0；23/23 手抽 override、203/203 第三方 Task hook、6 继承缺口 | 是 |
| `logs/v111-helpprobe-run1.log` | 2026-12-15 05:01 | 否 | 480 | v0.111.1 `HelpProbe`；`RESULT PASS rows=15 metrics=4`、EXIT=0 | 是 |
| `logs/v111-indep-auditprobe-build.log` | 2026-12-15 05:04 | 否 | 1 | v111 适配的独立审计探针构建；0 错误、0 警告 | 是 |
| `logs/v111-indep-auditprobe-run1.log` | 2026-12-15 05:03 | 否 | 625 | v0.111.1 原版独立审计探针首轮；`19 PASS / 1 FAIL`（Ennui 缺失）、EXIT=1 | 是 |
| `logs/v111-indep-auditprobe-run2.log` | 2026-12-15 05:06 | 否 | 627 | v0.111.1 适配版独立审计探针；`pass=19 fail=0 skip=1`、EXIT=0；能量归因、Loadout 首/尾优先级、pending 清理通过 | 是 |
| `logs/residual-risk-probe-build.log`、`logs/residual-risk-probe-build2.log` 至 `build5.log` | 2026-12-15 05:07 至 05:21 | 否 | 4 | `ResidualRiskProbe` 多轮构建；保留主程序集不得内置合成 `AbstractModel` 子类的过程 | 是 |
| `logs/residual-risk-synthetic-build.log` | 2026-12-15 05:15 | 否 | 1 | 合成形态伴随程序集构建；0 错误、0 警告 | 是 |
| `logs/v111-residual-risk-probe-run1.log`、`run2.log` | 2026-12-15 05:11 至 05:14 | 否 | 878 | 无效启动：合成 `AbstractModel` 子类放在探针程序集内，游戏停在 profile 初始化前，无探针断言 | 否 |
| `logs/v111-residual-risk-probe-run3.log`、`run4.log` | 2026-12-15 05:17 至 05:20 | 否 | 1257 | 测试夹具无效：伴随程序集加载上下文与主游戏不同，`sts2` 类型身份不一致；真实项通过、合成项失败 | 否 |
| `logs/v111-residual-risk-probe-run5.log` | 2026-12-15 05:22 | 否 | 631 | 最终有效；`RESULT PASS pass=35 fail=0`、1 SKIP、EXIT=0；23 个真实 override、0 漏扫，合成直接项装补丁、抽象/泛型跳过，6 缺口与 5 个小数场景通过 | 是 |
| `logs/v111-summon-chart-probe-run1.log` | 2026-12-15 05:24 | 否 | 468 | v0.111.1 图表探针首轮；断言 `PASS fail=0`，但 Steamworks 关闭阶段退出码 139；保留为退出不稳定证据 | 是 |
| `logs/v111-summon-chart-probe-run2.log` | 2026-12-15 05:26 | 否 | 479 | v0.111.1 图表探针复跑；`PASS fail=0`、480/660/760 各 11 行 `bad=0`、EXIT=0 | 是 |
| `logs/v111-verify-version.log`、`v111-check-release.log`、`v111-check-help-legend.log`、`v111-check-summon-keys.log` | 2026-12-15 05:08 | 否 | 2 | v0.111.1 环境静态门禁：`version-ok 1.20.0`、21/21、15 行/14 色/13 语言、12 文件 0 失败 | 是 |
| `logs/fullrun-71401-120-v111.log` | 2026-12-15 05:37 | 否 | 1087 | v0.111.1 完整 AutoSlayer 种子 71401（Silent）；击败三幕首领，49 层 AutoSlay max floor 保护主动放弃；`victory=False, abandoned=True`、`Run completed successfully`、EXIT=0；30 次战斗、50 条记录、0 条本 Mod ERROR、无未处理异常；23/23、203/203、6 缺口 | 是 |
| `logs/v111-final-load.log` | 2026-12-15 05:41 | 否 | 496 | 清理测试 Mod 后的最终 v0.111.1 无头加载；主 Mod 初始化成功、profile 就绪、历史 271/271；主菜单 95,944ms；外部 120 秒超时 EXIT=124；无测试 Mod 名称 | 是 |


## 1.19.0

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OstySummonProbe/` | 2026-12-15 00:38 | 否 | 143 | 奥斯提召唤与吸收探针源码、工程、清单与构建产物；目录整体登记；最终 `pass=28 fail=0` | 是 |
| `SummonChartProbe/` | 2026-12-15 00:43 | 否 | 106 | 召唤分区与 480/660/760 行对齐探针；目录整体登记 | 是 |
| `HelpProbe/` | 2026-12-15 00:46 | 否 | 95 | 帮助面板探针；检查 15 行图例与 4 个指标说明 | 是 |
| `check-summon-keys.py` | 2026-12-15 00:44 | 否 | 1 | 13 套语言新增键与帮助面板接线静态检查 | 是 |
| `logs/osty-probe-stdout-d.log` | 2026-12-15 00:58 | 否 | 569 | v0.115.0 奥斯提探针；真实召唤 6+32+2、骨头酿 4、吸收 5、旧数据聚合；`RESULT PASS pass=26 fail=0` | 是 |
| `logs/osty-probe-stdout-e.log` | 2026-12-15 01:21 | 否 | 711 | v0.115.0 中间奥斯提探针；曾测试父条+子条取较大值，后按旧实现改为相加 | 是 |
| `logs/osty-probe-stdout-f.log` | 2026-12-15 01:37 | 否 | 568 | v0.115.0 最终奥斯提探针；旧 JSON 父条余量 5+子条 5=10；`RESULT PASS pass=28 fail=0` | 是 |
| `logs/osty-probe-stdout-b.log` | 2026-12-15 00:45 | 否 | 691 | 修复异步实际量后的奥斯提探针；`pass=24 fail=0`（补药水前） | 是 |
| `logs/osty-probe-stdout.log` | 2026-12-15 00:40 | 否 | 554 | 首轮探针；读取异步 `__result` 失败，5 项召唤为 0；保留用于复核修复原因 | 是 |
| `logs/osty-probe-stdout-c.log` | 2026-12-15 00:52 | 否 | 548 | 补药水后重试；180 秒内未进入战斗，超时；保留为失败尝试 | 是 |
| `logs/summon-chart-probe-build.log`、`logs/summon-chart-probe-stdout.log` | 2026-12-15 00:43 | 否 | 517 | 图表探针构建与运行；480/660/760 宽 11 行 `bad=0`，`RESULT PASS fail=0` | 是 |
| `logs/help-probe-build.log`、`logs/help-probe-stdout.log` | 2026-12-15 00:47 | 否 | 522 | 帮助探针构建与运行；`RESULT PASS rows=15 metrics=4` | 是 |
| `logs/build-v115-119.log`、`logs/build-v111-119.log` | 2026-12-15 00:42 | 否 | 9 | 双版本 Release 构建；0 错误、7 个既有警告，DLL 哈希一致 | 是 |
| `logs/fullrun-71401-119b.log` | 2026-12-15 00:59 | 否 | 1263 | v0.115.0 标准 AutoSlayer 71401；victory、Defect、3/3 幕、49 层、28 战斗文件、57 来源、EXIT=0 | 是 |
| `logs/fullrun-71401-119-final.log` | 2026-12-15 01:32 | 否 | 1261 | 最终 DLL 的 v0.115.0 标准 AutoSlayer 71401；victory、Defect、3/3 幕、49 层、28 战斗文件、57 来源、EXIT=0 | 是 |
| `logs/fullrun-71401-119.log` | 2026-12-15 00:47 | 否 | 545 | 首次完整跑局；未加载 AutoSlay 测试门，停留在主菜单；保留为失败尝试 | 是 |
| `logs/check-summon-keys.log` | 2026-12-15 00:44 | 否 | 1 | 13 套语言键与帮助接线静态检查；`failures=0` | 是 |
| `logs/final-load-119.log` | 2026-12-15 01:16 | 否 | 520 | 移除探针后无头加载；`v1.19.0 initializing`、初始化成功；75 秒超时退出 | 是 |
| `logs/final-load-119b.log` | 2026-12-15 01:33 | 否 | 521 | 最终 DLL 安装后的无头加载；`v1.19.0 initializing`、初始化成功；75 秒超时退出 | 是 |
| `logs/verify-version-119.log`、`logs/check-release-119.log`、`logs/check-help-legend-119.log` | 2026-12-15 01:20 | 否 | 2 | 版本一致性、发布门禁与帮助图例静态检查；`version-ok`、21/21、15 行/14 色/13 语言 PASS | 是 |
| `logs/verify-version-119-final.log`、`logs/check-release-119-final.log`、`logs/check-summon-keys-final.log` | 2026-12-15 01:40 | 否 | 1 | 最终包版本一致性、21/21 发布门禁与 13 套语言键检查通过 | 是 |

## 1.18.0

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `PowerDrawProbe/` | 2026-12-14 21:10 | 否 | 128 | 第三方能力 hook 与能力来源召唤探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `logs/powerdrawprobe-180.log` | 2026-12-14 21:22 | 否 | 681 | v0.115.0 定向探针；`RESULT PASS pass=12 fail=0`（扩展真实唤起前） | 是 |
| `logs/powerdrawprobe-realinvoke.log` | 2026-12-14 22:08 | 否 | 565 | 真实「唤起」首轮探针；1 项失败，用于定位 `AmountOnTurnStart` 模拟 | 是 |
| `logs/powerdrawprobe-realinvoke2.log` | 2026-12-14 22:12 | 否 | 687 | v0.115.0 最终探针；`RESULT PASS pass=15 fail=0`；真实「唤起」`INVOKE=5→7` | 是 |
| `logs/powerdrawprobe-console*.log` | 2026-12-14 21:16 | 否 | 1767 | 探针开发期控制台日志；保留用于复核自动补丁与失败样本 | 是 |
| `logs/build-v115-180.log` | 2026-12-14 21:19 | 否 | 4 | v0.115.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `logs/build-v111-180.log` | 2026-12-14 21:29 | 否 | 4 | v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `logs/powerdrawprobe-build2.log` | 2026-12-14 21:22 | 否 | 0 | 最终探针构建；0 错误、0 警告 | 是 |
| `logs/autoslaygate-build.log` | 2026-12-14 21:33 | 否 | 0 | AutoSlay 测试门构建；0 错误 | 是 |
| `logs/fullrun-74101-180b.log` | 2026-12-14 21:34 | 否 | 933 | 标准 AutoSlayer 74101 尝试；600 秒上限，无本 Mod 未处理异常 | 是 |
| `logs/blitz-74101-180.log` | 2026-12-14 21:48 | 否 | 846 | Blitz AutoSlayer 74101 尝试；300 秒上限，无本 Mod 未处理异常 | 是 |
| `logs/fullrun-71401-180.log` | 2026-12-14 21:57 | 否 | 1285 | 标准 AutoSlayer 71401 尝试；600 秒上限，无本 Mod 未处理异常 | 是 |
| `logs/fullrun-71401-180-final.log` | 2026-12-14 22:03 | 否 | 1261 | 标准 AutoSlayer 71401 延长回归；victory、Defect、49 层、27 战斗文件、55 来源、EXIT=0 | 是 |
| `logs/blitz-71401-180.log` | 2026-12-14 21:59 | 否 | 1065 | 重复 Blitz 71401 尝试；为消除并行占用中止 | 是 |
| `logs/fullrun-74101-180.log` | 2026-12-14 21:21 | 否 | 529 | 标准 AutoSlayer 74101 首次尝试；600 秒上限，无本 Mod 未处理异常 | 是 |
| `logs/powerdrawprobe-build3.log` | 2026-12-14 22:08 | 否 | 0 | 扩展真实「唤起」后的探针构建；0 错误 | 是 |
| `logs/final-load-180.log` | 2026-12-14 22:12 | 否 | 398 | 最终安装后的无头加载；`v1.18.0 initializing`、初始化成功；无本 Mod 异常 | 是 |
| `logs/verify-version.log` | 2026-12-14 22:13 | 否 | 0 | 版本一致性检查；`version-ok 1.18.0` | 是 |
| `logs/check-release.log` | 2026-12-14 22:13 | 否 | 1 | 1.18.0 发布门禁；21/21 PASS | 是 |
| `logs/build-v115-first.log`、`build-v115-second.log` | 2026-12-14 21:05 | 否 | 10 | 首次编译与修复编译日志；保留作为构建记录 | 是 |

## 1.17.1

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `CardNameProbe/` | 2026-12-14 20:03 | 否 | 7 | 卡牌名称探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `build-v115-final.log` | 2026-12-14 20:02 | 否 | 1 | 1.17.1 v0.115.0 Release 构建；0 错误 | 是 |
| `build-v111.log` | 2026-12-14 20:03 | 否 | 4 | 1.17.1 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `card-name-probe-build3.log` | 2026-12-14 20:05 | 否 | 1 | 卡牌名称探针最终构建；0 错误、0 警告 | 是 |
| `card-name-probe-stdout3.log` | 2026-12-14 20:07 | 否 | 382 | v0.115.0 卡牌名称探针最终运行；官方全卡、事件、无色、先古均 0 失败；图表标签 PASS | 是 |
| `final-load-v115.log` | 2026-12-14 20:10 | 否 | 486 | 移除探针后的最终无头加载；`v1.17.1 initializing`、初始化成功；无本 Mod 异常 | 是 |
| `check-release.log` | 2026-12-14 20:10 | 否 | 1 | 1.17.1 发布门禁；21/21 PASS | 是 |
| `check-release-final.log` | 2026-12-14 20:11 | 否 | 1 | 提交二进制后的最终发布门禁；21/21 PASS | 是 |
| `verify-version.log` | 2026-12-14 20:10 | 否 | 1 | 版本一致性检查；`version-ok 1.17.1` | 是 |

## 1.16.0

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `build-v111.log` | 2026-12-13 02:58 | 否 | 4 | 1.16.0 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v115.log` | 2026-12-13 02:44 | 否 | 4 | 1.16.0 v0.115.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `AutoSlayGate/` | 2026-12-13 02:46 | 否 | 76 | v0.115.0 AutoSlayer 测试门源码、清单与构建产物；目录整体登记 | 是 |
| `autoslay-gate-build.log` | 2026-12-13 02:46 | 否 | 1 | AutoSlayer 测试门构建；0 错误、0 警告 | 是 |
| `autoslay-v115-71401-stdout.log` | 2026-12-13 02:55 | 否 | 1231 | v0.115.0 完整 AutoSlay 种子 71401；victory、3/3 幕、49 层；存档对照通过 | 是 |
| `HelpProbe/` | 2026-12-13 02:56 | 否 | 94 | 帮助面板探针源码、清单与构建产物；目录整体登记 | 是 |
| `help-probe-build.log` | 2026-12-13 02:56 | 否 | 1 | 帮助面板探针构建；0 错误、0 警告 | 是 |
| `help-probe-stdout.log` | 2026-12-13 02:58 | 否 | 521 | v0.115.0 帮助面板探针；15 行图例、2 个新增指标；RESULT PASS | 是 |
| `load-v115-stdout.log` | 2026-12-13 02:45 | 否 | 522 | v0.115.0 安装后首次加载；`v1.16.0`；无本 Mod `InitProfileId` 警告 | 是 |
| `final-load-1.16.0-stdout.log` | 2026-12-13 03:00 | 否 | 522 | 清理测试 Mod 后的最终无头加载；236 局历史读取 | 是 |
| `check-help-legend.log` | 2026-12-13 03:00 | 否 | 1 | 图例静态门禁；15 行、14 色、13 语言 PASS | 是 |
| `check-release-1.16.0.log` | 2026-12-13 03:01 | 否 | 1 | 1.16.0 发布门禁；16/16 PASS | 是 |
| `check-release-1.16.0-final.log` | 2026-12-13 03:05 | 否 | 1 | 最终发布门禁；16/16 PASS | 是 |
| `verify-version-1.16.0.log` | 2026-12-13 03:01 | 否 | 1 | 版本一致性检查；`version-ok 1.16.0` | 是 |

## 1.15.6

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `build-v111.log` | 2026-12-01 22:26 | 否 | 4 | 1.15.6 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-12-01 22:26 | 否 | 4 | 1.15.6 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `ButtonProbe/` | 2026-12-01 22:27 | 否 | 102 | 1.15.6 按钮探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `button-probe-build.log` | 2026-12-01 22:27 | 否 | 1 | 按钮探针构建；0 错误、0 警告 | 是 |
| `button-probe-stdout.log` | 2026-12-01 22:28 | 否 | 332 | v0.114.0 按钮探针；`210×58`、字号 33、边距 2、位置、文字与双窗检查；RESULT PASS | 是 |
| `check-release-1.15.6.log` | 2026-12-01 22:31 | 否 | 1 | 1.15.6 发布门禁；16/16 PASS | 是 |
| `check-release-1.15.6-final.log` | 2026-12-01 22:32 | 否 | 1 | 最终发布门禁；16/16 PASS | 是 |
| `verify-version-1.15.6.log` | 2026-12-01 22:31 | 否 | 1 | 版本一致性检查；`version-ok 1.15.6` | 是 |
| `install-load-1.15.6-stdout.log` | 2026-12-01 22:30 | 否 | 350 | 移除探针后的无头加载；`v1.15.6 initializing`、`initialized successfully`；探针未加载 | 是 |

## 1.15.5

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `build-v111.log` | 2026-12-01 22:13 | 否 | 4 | 1.15.5 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-12-01 22:13 | 否 | 4 | 1.15.5 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `ButtonProbe/` | 2026-12-01 22:14 | 否 | 102 | 1.15.5 按钮探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `button-probe-build.log` | 2026-12-01 22:14 | 否 | 0.4 | 按钮探针构建；0 错误、0 警告 | 是 |
| `button-probe-stdout.log` | 2026-12-01 22:15 | 否 | 345 | v0.114.0 按钮探针；尺寸、字号、位置、文字与双窗检查；RESULT PASS | 是 |
| `check-release-1.15.5.log` | 2026-12-01 22:16 | 否 | 0.6 | 1.15.5 发布门禁；16/16 PASS | 是 |
| `verify-version-1.15.5.log` | 2026-12-01 22:16 | 否 | 0.1 | 版本一致性检查；`version-ok 1.15.5` | 是 |
| `install-load-1.15.5-stdout.log` | 2026-12-01 22:17 | 否 | 350 | 移除探针后的无头加载；`v1.15.5 initializing`、`initialized successfully`；70 秒超时退出码 124 | 是 |
| `check-release-1.15.5-final.log` | 2026-12-01 22:18 | 否 | 0.6 | 最终发布门禁；16/16 PASS | 是 |

## 1.15.4

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `build-v111.log` | 2026-12-01 21:57 | 否 | 4 | 1.15.4 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-12-01 21:57 | 否 | 4 | 1.15.4 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `ButtonProbe/` | 2026-12-01 21:57 | 否 | 102 | 1.15.4 按钮探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `button-probe-build.log` | 2026-12-01 21:57 | 否 | 0.4 | 按钮探针构建；0 错误、0 警告 | 是 |
| `button-probe-stdout.log` | 2026-12-01 21:59 | 否 | 332 | v0.114.0 按钮探针；尺寸、字号、位置、文字与双窗检查；RESULT PASS | 是 |
| `check-release-1.15.4.log` | 2026-12-01 22:01 | 否 | 0.6 | 1.15.4 发布门禁；16/16 PASS | 是 |
| `install-load-1.15.4-stdout.log` | 2026-12-01 22:03 | 否 | 332 | 移除探针后的无头加载；`v1.15.4 initializing`、`initialized successfully`；75 秒超时退出码 124 | 是 |
| `check-release-1.15.4-final.log` | 2026-12-01 22:04 | 否 | 0.6 | 最终发布门禁；16/16 PASS | 是 |
| `verify-version-1.15.4.log` | 2026-12-01 22:04 | 否 | 0.1 | 版本一致性检查；`version-ok 1.15.4` | 是 |

## 1.15.3

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `build-v111.log` | 2026-11-30 04:14 | 否 | 4 | 1.15.3 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-30 04:14 | 否 | 4 | 1.15.3 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `load-1.15.3-stdout.log` | 2026-11-30 04:17 | 否 | 343 | 安装后无头加载；加载 PCK、`v1.15.3 initializing`；75 秒超时退出码 124 | 是 |
| `check-release-1.15.3.log` | 2026-11-30 04:18 | 否 | 1 | 1.15.3 发布门禁；16/16 PASS | 是 |
| `check-release-1.15.3-final.log` | 2026-11-30 04:20 | 否 | 1 | 最终发布门禁；16/16 PASS | 是 |
| `check-release-1.15.3-backfill.log` | 2026-11-30 04:28 | 否 | 1 | 发布回填后门禁复跑；16/16 PASS | 是 |
| `gh-release-create.log` | 2026-11-30 04:21 | 否 | 0.1 | GitHub Release v1.15.3 创建输出 URL | 是 |

## 1.15.2

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `check-defaults.py` | 2026-11-30 00:01 | 否 | 4 | 检查默认值、版本、13 条说明、加载路径不写偏好，并比对重置后的偏好 | 是 |
| `check-defaults.log` | 2026-11-30 00:01 | 否 | 1 | 静态检查；10/10 PASS | 是 |
| `check-defaults-after-reset.log` | 2026-11-30 00:04 | 否 | 1 | 重置后偏好逐字段检查；10/10 PASS | 是 |
| `build-v111.log` | 2026-11-30 00:02 | 否 | 4 | 1.15.2 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-30 00:02 | 否 | 4 | 1.15.2 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `install-load.log` | 2026-11-30 00:03 | 否 | 331 | 覆盖安装后无头加载；`v1.15.2 initializing`、827/459、`Ctrl+F8` 注册；75 秒强制结束退出码 124 | 是 |
| `prefs-before-install.sha` | 2026-11-30 00:03 | 否 | 1 | 覆盖安装前的用户偏好哈希 | 是 |
| `prefs-after-install.sha` | 2026-11-30 00:03 | 否 | 1 | 覆盖安装后的用户偏好哈希；与安装前相同 | 是 |
| `prefs-after-load.sha` | 2026-11-30 00:03 | 否 | 1 | 无头加载后的用户偏好哈希；与安装前相同 | 是 |
| `check-release.log` | 2026-11-30 00:10 | 否 | 1 | 1.15.2 发布门禁；12/12 PASS | 是 |
| `check-defaults-final.log` | 2026-11-30 00:10 | 否 | 1 | 最终静态检查与偏好逐字段比对；10/10 PASS | 是 |
| `CombatOracleProbe/` | 2026-11-30 01:09 | 否 | 352 | 1.15.2 事件流探针源码、`HandDrawPhase` 补丁、工程与构建产物；含 v0.114.0 与 v0.111.1 构建 | 是 |
| `AutoSlayGate/` | 2026-11-30 01:10 | 否 | 94 | AutoSlay 测试门源码、清单与 v0.114.0/v0.111.1 构建产物 | 是 |
| `CombatOracleProbe/manifest-v111.json` | 2026-11-30 01:48 | 否 | 1 | v0.111.1 Oracle 探针清单；`min_game_version=0.111.1` | 是 |
| `build-gate-v111.log` | 2026-11-30 01:48 | 否 | 1 | v0.111.1 AutoSlay 测试门构建；0 错误、0 警告 | 是 |
| `build-oracle-v111.log` | 2026-11-30 01:48 | 否 | 1 | v0.111.1 Oracle 探针构建；0 错误、0 警告 | 是 |
| `compare_combat_oracle.py` | 2026-11-30 01:20 | 否 | 15 | 事件流与 Mod 战斗比对器；支持按 `HandDrawPhase` 汇总，旧数据回退按回合 | 是 |
| `oracle-probe-build-v2.log` | 2026-11-30 01:19 | 否 | 1 | 首次 `HandDrawPhase` 构建失败；静态字段访问错误 | 是 |
| `oracle-probe-build-v2b.log` | 2026-11-30 01:20 | 否 | 1 | 最终 Oracle 探针构建；0 错误、0 警告 | 是 |
| `autoslay-gate-build.log` | 2026-11-30 01:10 | 否 | 0.4 | 测试门构建；0 错误、0 警告 | 是 |
| `oracle-v114-v2-stdout.log` | 2026-11-30 01:33 | 否 | 879 | v0.114.0 第二次完整 AutoSlay；退出码 0；floor 49 victory | 是 |
| `oracle-v114-v2-game.log` | 2026-11-30 01:33 | 否 | 143 | 同一跑局的游戏日志 | 是 |
| `oracle-compare-v114-v2.txt` | 2026-11-30 01:33 | 否 | 6 | 最终逐场比对；28 PASS、0 SKIP、0 DIFF；总量 5051/444/538/75 一致 | 是 |
| `oracle-compare-v114-initial.txt` | 2026-11-30 01:33 | 否 | 7 | 第一次 Oracle 结果；8 PASS、20 DIFF，全部为同回合额外手牌抽取虚增 5 | 是 |
| `oracle-compare-v111-regression.txt` | 2026-11-30 01:25 | 否 | 7 | v0.111.1 旧数据回归；31 PASS、1 SKIP、0 DIFF | 是 |
| `oracle-v114-stdout.log` | 2026-11-30 01:25 | 否 | 873 | v0.114.0 第一次完整 AutoSlay；退出码 0 | 是 |
| `oracle-v114-game.log` | 2026-11-30 01:25 | 否 | 144 | 第一次跑局游戏日志 | 是 |
| `oracle-v111-stdout.log` | 2026-11-30 01:58 | 否 | 820 | v0.111.1 1.15.2 完整 AutoSlay；退出码 0；49 层；29 场 Mod、30 场 Oracle | 是 |
| `oracle-v111-game.log` | 2026-11-30 01:58 | 否 | 139 | 同一 v0.111.1 跑局的游戏日志 | 是 |
| `oracle-compare-v111-1152.txt` | 2026-11-30 02:00 | 否 | 5 | v0.111.1 逐场比对；29 PASS、1 SKIP_EMPTY、0 DIFF；总量 4720/709/473/165 一致 | 是 |
| `oracle-compare-v111-1152.json` | 2026-11-30 02:00 | 否 | 53 | 同一比对的 JSON 明细 | 是 |
| `analyze_untracked.py` | 2026-11-30 02:17 | 否 | 6 | 按 Oracle 事件流回放块池，定位 `UNTRACKED` 的已消耗无来源格挡 | 是 |
| `untracked-v111-analysis.txt` | 2026-11-30 02:17 | 否 | 1 | v0.111.1 `UNTRACKED=232` 回放；实际 232、模拟 232，逐层一致 | 是 |
| `untracked-v114-analysis.txt` | 2026-11-30 02:17 | 否 | 1 | v0.114.0 旧数据回放；实际 172、模拟 154，8 层不一致，留作后续定位 | 是 |
| `analyze_untracked_turnaware.py` | 2026-11-30 02:41 | 否 | 9 | 按 AutoSlay 日志的真实回合切分，回合开始清空块池；修正 v0.114.0 `UNTRACKED` 回放 | 是 |
| `untracked-v114-turnaware.txt` | 2026-11-30 02:41 | 否 | 2 | v0.114.0 修正回放；实际 172、修正 172，逐层一致 | 是 |
| `untracked-v111-turnaware.txt` | 2026-11-30 02:41 | 否 | 2 | v0.111.1 对照；实际 232、修正 232，无额外回合 | 是 |

说明：覆盖安装 1.15.2 时只替换 DLL、manifest 与随包 `settings.cfg`，用户偏好哈希在安装前后和加载后均未变化。随后按用户明确要求重置 `mod_prefs.json`；重置前备份在 `TMP/1.15.2/mod_prefs-before-reset.json`。`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。

说明：1.15.2 的 v0.114.0 Oracle 使用 `CombatOracleProbe/` 与 `AutoSlayGate/`；第一次跑局 20 DIFF 证明 Oracle 按回合合并额外手牌，第二次按 `HandDrawPhase` 复跑 28/28 PASS。测试 Mod 已移出游戏 `mods`。

说明：v0.111.1 使用同一探针源码按 v0.111.1 的 `sts2.dll` 重新构建；`manifest-v111.json` 声明 `min_game_version=0.111.1`。第 39 层空来源事件战斗按设计 `SKIP_EMPTY`。测试 Mod 已移出游戏 `mods`；`settings.save` 与 `mod_prefs.json` 哈希在测试前后不变。

## 1.15.1

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `check-settings-copy.py` | 2026-11-29 23:35 | 否 | 2 | 检查 13 条设置页说明无语言清单，并检查贡献面板默认值 | 是 |
| `check-settings-copy.log` | 2026-11-29 23:35 | 否 | 1 | 静态检查日志；`RESULT PASS` | 是 |
| `build-v111.log` | 2026-11-29 23:37 | 否 | 4 | 1.15.1 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 23:37 | 否 | 4 | 1.15.1 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `install-load.log` | 2026-11-29 23:39 | 否 | 332 | 安装后无头加载；`v1.15.1 initializing`、827/459、`Ctrl+F8` 注册；75 秒强制结束退出码 124 | 是 |

说明：安装前用户 `mod_prefs.json` 备份在 `TMP/1.15.1/mod_prefs-before.json`；安装时只把 `feature_toggles.contribution_panel` 改为 `true`。`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。

## 1.15.0

| 文件名 | 创建时间 | 是否清理 | 文件大小(KB) | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `AllLanguagesProbe/` | 2026-11-29 21:45 | 否 | 432 | 全语言探针源码、工程、清单、官方术语 Oracle 与构建中间文件 | 是 |
| `build-v111.log` | 2026-11-29 21:59 | 否 | 4 | 1.15.0 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 21:59 | 否 | 4 | 1.15.0 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `probe-build.log` | 2026-11-29 21:45 | 否 | 1 | 全语言探针构建；0 错误、0 警告 | 是 |
| `probe-window.log` | 2026-11-29 21:56 | 否 | 337 | 2560×1440 全语言探针；119 项 PASS；11 套新语言截图成功 | 是 |
| `install-load.log` | 2026-11-29 22:00 | 否 | 329 | 正式安装后无头加载；`v1.15.0 initializing`、756/423、`Ctrl+F8` 注册；加载后 75 秒强制结束;退出码 -1 | 是 |
| `all-lang-jpn.png` | 2026-11-29 21:56 | 否 | 187 | 日语卡牌/药水悬停面板 | 是 |
| `all-lang-kor.png` | 2026-11-29 21:56 | 否 | 173 | 韩语卡牌/药水悬停面板 | 是 |
| `all-lang-deu.png` | 2026-11-29 21:56 | 否 | 192 | 德语卡牌/药水悬停面板 | 是 |
| `all-lang-fra.png` | 2026-11-29 21:56 | 否 | 193 | 法语卡牌/药水悬停面板 | 是 |
| `all-lang-ita.png` | 2026-11-29 21:56 | 否 | 196 | 意大利语卡牌/药水悬停面板 | 是 |
| `all-lang-spa.png` | 2026-11-29 21:56 | 否 | 191 | 卡斯蒂利亚西班牙语卡牌/药水悬停面板 | 是 |
| `all-lang-esp.png` | 2026-11-29 21:56 | 否 | 196 | 拉丁美洲西班牙语卡牌/药水悬停面板 | 是 |
| `all-lang-ptb.png` | 2026-11-29 21:56 | 否 | 190 | 巴西葡萄牙语卡牌/药水悬停面板 | 是 |
| `all-lang-rus.png` | 2026-11-29 21:56 | 否 | 197 | 俄语卡牌/药水悬停面板 | 是 |
| `all-lang-pol.png` | 2026-11-29 21:56 | 否 | 206 | 波兰语卡牌/药水悬停面板 | 是 |
| `all-lang-ind.png` | 2026-11-29 21:56 | 否 | 190 | 印尼语卡牌/药水悬停面板 | 是 |

说明:`AllLanguagesProbe/` 的 `obj/` 是构建中间文件,整目录登记;探针已移出游戏 `mods`,保存于 `TMP/1.15.0/removed-probe/`。`8.TEST/**/*.log` 由 `.gitignore` 排除,保留本地证据。

## 1.14.4

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OddsSummaryProbe/` | 2026-11-29 16:59 | 否 | 178 | 1.14.4 双语 UI 探针源码、工程、清单与 obj 构建中间文件；检查中文保持、英文字典逐字、旧英文拒绝 | 是 |
| `build-v111.log` | 2026-11-29 17:00 | 否 | 4 | 1.14.4 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 17:00 | 否 | 4 | 1.14.4 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `probe-build.log` | 2026-11-29 17:00 | 否 | 1 | 1.14.4 探针构建；0 错误、0 警告 | 是 |
| `probe-headless.log` | 2026-11-29 17:01 | 否 | 333 | 无头双语探针；`enText=True`、`RESULT PASS`；截图因无窗口失败；退出码 0 | 是 |
| `probe-window.log` | 2026-11-29 17:01 | 否 | 257 | 2560×1440 窗口探针；三张截图成功，`RESULT PASS`，退出码 0 | 是 |
| `odds-topbar-layout.png` | 2026-11-29 17:01 | 否 | 66 | 1.14.4 顶栏布局截图；布局未变 | 是 |
| `odds-card-panel.png` | 2026-11-29 17:01 | 否 | 116 | 1.14.4 中文卡牌悬停面板截图 | 是 |
| `odds-potion-panel.png` | 2026-11-29 17:01 | 否 | 109 | 1.14.4 中文药水悬停面板截图 | 是 |
| `install-load.log` | 2026-11-29 17:03 | 否 | 329 | 正式安装后无头加载；`v1.14.4 initializing`、`Ctrl+F8` 注册、756/423；75 秒超时退出码 124，不是崩溃 | 是 |

说明：`8.TEST/1.14.4/OddsSummaryProbe/` 的 `obj/` 是探针构建中间文件，整目录登记；`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。英文界面未实际切换，英语检查读取 `EN` 字典。

## 1.14.3

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OddsSummaryProbe/` | 2026-11-29 08:02 | 否 | 176 | 1.14.3 UI 探针源码、工程、清单与 obj 构建中间文件；逐字检查药水标题、掉落文案、卡牌「未记入本组」并拒绝旧词 | 是 |
| `build-v111.log` | 2026-11-29 08:04 | 否 | 4 | 1.14.3 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 08:04 | 否 | 4 | 1.14.3 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `probe-build.log` | 2026-11-29 08:04 | 否 | 1 | 1.14.3 探针构建；0 错误、0 警告 | 是 |
| `probe-headless.log` | 2026-11-29 08:04 | 否 | 333 | 无头探针；逐字检查 PASS，截图因无窗口失败，`RESULT PASS`，退出码 0 | 是 |
| `probe-window.log` | 2026-11-29 08:05 | 否 | 257 | 2560×1440 窗口探针；三张截图成功，`RESULT PASS`，退出码 0 | 是 |
| `odds-topbar-layout.png` | 2026-11-29 08:05 | 否 | 66 | 1.14.3 顶栏布局截图；布局未变 | 是 |
| `odds-card-panel.png` | 2026-11-29 08:05 | 否 | 116 | 1.14.3 卡牌悬停面板截图；显示「未记入本组」 | 是 |
| `odds-potion-panel.png` | 2026-11-29 08:05 | 否 | 109 | 1.14.3 药水悬停面板截图；显示新标题与完整新说明 | 是 |
| `install-load.log` | 2026-11-29 08:08 | 否 | 329 | 正式安装后无头加载；`v1.14.3 initializing`、设置页与 `Ctrl+F8` 注册、756/423；75 秒超时退出码 124，不是崩溃 | 是 |

说明：`8.TEST/1.14.3/OddsSummaryProbe/` 的 `obj/` 是探针构建中间文件，整目录登记；`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。探针已从游戏 `mods` 移出。

## 1.14.2

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OddsSummaryProbe/` | 2026-11-29 06:49 | 否 | 175 | 1.14.2 UI 探针源码、工程、清单与构建产物；检查 202 行宽、144 文本宽、6 间距、24 组前留白、最长文本与药水保底说明 | 是 |
| `build-v111.log` | 2026-11-29 06:56 | 否 | 4 | 1.14.2 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 06:56 | 否 | 4 | 1.14.2 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `probe-build.log` | 2026-11-29 06:56 | 否 | 1 | 1.14.2 探针构建；0 错误、0 警告 | 是 |
| `probe-stdout.log` | 2026-11-29 06:51 | 否 | 332 | 首轮无头探针；截图失败，`RESULT PASS`；保留作对照 | 是 |
| `probe-widths.log` | 2026-11-29 06:54 | 否 | 333 | 测量最长文本宽度：0.5%/18.3% 121、18.3%/18.3% 133、100%/100% 122 | 是 |
| `probe-final-headless.log` | 2026-11-29 06:56 | 否 | 333 | 最终无头探针；`RESULT PASS`，截图因无窗口失败 | 是 |
| `probe-final-window.log` | 2026-11-29 06:56 | 否 | 257 | 最终 2560×1440 窗口探针；三张截图成功，`RESULT PASS`，退出码 0 | 是 |
| `odds-topbar-layout.png` | 2026-11-29 06:56 | 否 | 66 | 1.14.2 顶栏布局截图；两项整体右移、间距缩小 | 是 |
| `odds-card-panel.png` | 2026-11-29 06:56 | 否 | 116 | 1.14.2 卡牌悬停面板截图 | 是 |
| `odds-potion-panel.png` | 2026-11-29 06:56 | 否 | 104 | 1.14.2 药水悬停面板与保底说明截图 | 是 |
| `install-load-console.log` | 2026-11-29 06:59 | 否 | 331 | 正式安装后无头加载；`v1.14.2 initializing`、设置页与 `Ctrl+F8` 注册；75 秒超时退出码 124，不是崩溃 | 是 |

说明：`8.TEST/1.14.2/OddsSummaryProbe/` 的 `bin/`、`obj/` 是构建产物，整目录登记；`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。

## 1.13.2

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `ChartAlignProbe/` | 2026-11-29 00:00 | 否 | 78 | 1.13.2 贡献图表行对齐探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `chart-align-probe-build.log` | 2026-11-29 00:02 | 否 | 0.3 | 探针构建；0 错误、0 警告 | 是 |
| `build-v111.log` | 2026-11-29 00:01 | 否 | 3.7 | 1.13.2 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 00:01 | 否 | 3.7 | 1.13.2 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `chart-align-v111-stdout.log` | 2026-11-29 00:05 | 否 | 316 | v0.111.1 ChartAlignProbe：480/660/760 宽、29 行、bad=0、RESULT PASS；exit 0 | 是 |
| `install-load-stdout.log` | 2026-11-29 00:08 | 否 | 322 | 移除探针后的干净安装加载：v1.13.2 initializing、设置页、Ctrl+F8、755/422；无头 75 秒超时 exit 124 | 是 |

说明：`chart-align-game.log` 与 `install-load-game.log` 未生成，游戏日志实际写入 stdout；stdout 已登记。`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。

## 1.13.3

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `CombatOracleProbe/` | 2026-11-29 01:45 | 否 | 176 | 1.13.3 v0.111.1 事件流 Oracle 探针源码、工程、清单与构建产物；目录整体登记 | 是 |
| `AutoSlayGate/` | 2026-11-29 01:45 | 否 | 5 | v0.111.1 AutoSlay 测试门 DLL 与清单 | 是 |
| `compare_combat_oracle.py` | 2026-11-29 02:00 | 否 | 12 | 逐场比对伤害、实际格挡、升级格挡、出牌、抽牌、UNTRACKED 格挡与无上下文格挡 | 是 |
| `oracle-probe-build.log` | 2026-11-29 01:45 | 否 | 0.3 | 首次 Oracle 探针构建；0 错误、0 警告 | 是 |
| `oracle-probe-build-v1133.log` | 2026-11-29 02:01 | 否 | 0.3 | 1.13.3 探针构建；0 错误、0 警告 | 是 |
| `oracle-probe-build-v1133b.log` | 2026-11-29 02:01 | 否 | 0.4 | 重命名程序集后的 1.13.3 探针构建；0 错误、0 警告 | 是 |
| `oracle-probe-build-final.log` | 2026-11-29 02:15 | 否 | 1 | 测试目录迁移后的最终探针构建；0 错误、0 警告 | 是 |
| `build-v1133-v111.log` | 2026-11-29 02:00 | 否 | 4 | 1.13.3 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v1133-v114.log` | 2026-11-29 02:00 | 否 | 4 | 1.13.3 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `oracle-1-stdout.log` | 2026-11-29 01:56 | 否 | 868 | 1.13.2 v0.111.1 种子 1 完整 Oracle 跑局；exit 0 | 是 |
| `oracle-1-game.log` | 2026-11-29 01:56 | 否 | 149 | 同一跑局游戏日志 | 是 |
| `oracle-compare-seed1.txt` | 2026-11-29 01:58 | 否 | 7 | 1.13.2 种子 1 逐场比对；30 PASS、1 DIFF（第 39 层明晰抽牌）、1 SKIP_EMPTY | 是 |
| `oracle-1-1133-stdout.log` | 2026-11-29 02:10 | 否 | 816 | 1.13.3 v0.111.1 种子 1 完整 Oracle 跑局；exit 0；主 Mod `v1.13.3 initializing` | 是 |
| `oracle-1-1133-game.log` | 2026-11-29 02:10 | 否 | 150 | 同一跑局游戏日志 | 是 |
| `oracle-compare-1133.txt` | 2026-11-29 02:12 | 否 | 7 | 31 PASS、1 SKIP（无来源事件战斗）、0 DIFF；UNTRACKED 格挡 141、事件流无上下文格挡 58908 | 是 |

说明：`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。`CombatOracleProbe/` 的 `bin/`、`obj/` 是构建产物，整目录登记。

## 1.14.1

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OddsSummaryProbe/` | 2026-11-29 06:24 | 否 | 274 | 1.14.1 UI 探针源码、工程、清单与构建产物；检查单行纯数值、无顶栏汉字、248 宽、20 号字、HBox 间距与悬停面板 | 是 |
| `build-v111.log` | 2026-11-29 06:25 | 否 | 4 | 1.14.1 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114.log` | 2026-11-29 06:25 | 否 | 4 | 1.14.1 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `probe-build.log` | 2026-11-29 06:25 | 否 | 0.3 | 1.14.1 探针初次构建；0 错误、0 警告 | 是 |
| `probe-build2.log` | 2026-11-29 06:32 | 否 | 0.3 | 最终探针构建；0 错误、0 警告 | 是 |
| `odds-layout-console.log` | 2026-11-29 06:26 | 否 | 334 | 无头 UI 探针；逻辑和标签 PASS，截图因无头纹理失败；窗口运行已覆盖 | 是 |
| `odds-layout-window-console.log` | 2026-11-29 06:26 | 否 | 263 | 首次 2560×1440 窗口 UI 探针；`RESULT PASS`、退出码 0；截图后被最终运行覆盖 | 是 |
| `odds-layout-window2-console.log` | 2026-11-29 06:33 | 否 | 258 | 最终 2560×1440 窗口 UI 探针；`RESULT PASS`、退出码 0；生成三张最终截图 | 是 |
| `odds-topbar-layout.png` | 2026-11-29 06:33 | 否 | 65 | 2560×1440 顶栏双指示器布局；卡牌 `0.5% / 18.3%`、药水 `0% / 2.5%`，无重叠 | 是 |
| `odds-card-panel.png` | 2026-11-29 06:33 | 否 | 116 | 卡牌悬停面板渲染截图 | 是 |
| `odds-potion-panel.png` | 2026-11-29 06:33 | 否 | 79 | 药水悬停面板渲染截图 | 是 |
| `install-load-console.log` | 2026-11-29 06:28 | 否 | 330 | 正式安装后无头加载；`v1.14.1 initializing`、设置页与 `Ctrl+F8` 注册；75 秒超时退出码 124，不是崩溃 | 是 |

说明：`8.TEST/**/*.log` 由 `.gitignore` 排除，保留本地证据。游戏 `--log-file` 未生成独立 stdout 文件，实际输出写入 console 日志。`OddsSummaryProbe/` 的 `bin/`、`obj/` 是构建产物，整目录登记。

## 1.14.0

| 文件名 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `OddsSummaryProbe/` | 2026-11-29 02:42 | 否 | 270 | 1.14.0 UI 探针源码、工程、清单与构建产物；检查金卡图标、普通/精英双数值、药水双数值、紧凑间距与说明换行；目录整体登记 | 是 |
| `odds-probe-build-final.log` | 2026-11-29 02:51 | 否 | 0.3 | 最终探针构建；0 错误、0 警告 | 是 |
| `build-v111b.log` | 2026-11-29 02:50 | 否 | 4 | 1.14.0 v0.111.1 Release 构建；0 错误、7 个既有警告 | 是 |
| `build-v114b.log` | 2026-11-29 02:50 | 否 | 4 | 1.14.0 v0.114.0 Release 构建；0 错误、7 个既有警告 | 是 |
| `odds-layout-final-console.log` | 2026-11-29 02:51 | 否 | 250 | 最终 2560×1440 窗口渲染探针；RESULT PASS、退出码 0；截图两张 | 是 |
| `odds-card-panel.png` | 2026-11-29 02:51 | 否 | 117 | 2560×1440 卡牌面板渲染截图；金卡图标、普通/精英摘要、紧凑表格与换行说明 | 是 |
| `odds-potion-panel.png` | 2026-11-29 02:51 | 否 | 82 | 2560×1440 药水面板渲染截图；普通/精英两行与强制 100% 路径 | 是 |
| `install-load-1140-console.log` | 2026-11-29 02:57 | 否 | 322 | 正式安装后无头加载；`v1.14.0 initializing`、设置页与 `Ctrl+F8` 注册；75 秒超时退出码 124，不是崩溃 | 是 |

说明：游戏 `--log-file` 未生成独立游戏日志，实际输出写入 `odds-layout-final-console.log`。`OddsSummaryProbe/` 的 `bin/`、`obj/` 是构建产物，整目录登记。


## 1.17.0

| 文件 | 创建时间 | 是否清理 | 文件大小（KB） | 用途 | 引用和复用 |
|---|---|---|---|---|---|
| `MaxHpProbe/` | 2026-12-13 03:46 | 否 | 119 | 定向最大生命值探针：获得、未溢出损失、溢出损失、JSON、旧 JSON 与图表 | 是 |
| `AutoSlayGate/` | 2026-12-13 03:47 | 否 | 76 | 测试门：使 `--autoslay` 在发行版生效 | 是 |
| `HelpProbe/` | 2026-12-13 03:52 | 否 | 94 | 帮助面板 15 行/3 指标探针 | 是 |
| `AllLanguagesProbe/` | 2026-12-13 03:57 | 否 | 1173 | 13 套语言键、占位符与官方专名探针 | 是 |
| `logs/build-v115-final.log` | 2026-12-13 04:02 | 否 | 4 | v0.115.0 最终 Release 构建 | 是 |
| `logs/build-v111-final.log` | 2026-12-13 04:03 | 否 | 4 | v0.111.1 最终 Release 构建 | 是 |
| `logs/build-v115-review.log` | 2026-12-13 04:45 | 否 | 4 | 审查修正后 v0.115.0 Release 构建；0 错误 | 是 |
| `logs/build-v111-review.log` | 2026-12-13 04:46 | 否 | 5 | 审查修正后 v0.111.1 Release 构建；0 错误 | 是 |
| `logs/build-v115-review2.log` | 2026-12-13 05:02 | 否 | 4 | 最终注释/空白清理后复跑；0 错误 | 是 |
| `logs/build-v111-review2.log` | 2026-12-13 05:02 | 否 | 4 | 最终复跑；0 错误 | 是 |
| `logs/maxhp-v115-71701-console.log` | 2026-12-13 03:49 | 否 | 582 | 定向探针 9/0 与 JSON 持久化 | 是 |
| `logs/maxhp-chart-v115-71702-console.log` | 2026-12-13 03:51 | 否 | 708 | 图表 4 项探针，总 13/0 | 是 |
| `logs/maxhp-oldjson-v115-71703-console.log` | 2026-12-13 03:57 | 否 | 710 | 旧 JSON 2 项，总 15/0 | 是 |
| `logs/help-probe-v115-console.log` | 2026-12-13 03:53 | 否 | 524 | 帮助面板 15 行/3 指标 | 是 |
| `logs/all-languages-v115-console.log` | 2026-12-13 04:00 | 否 | 998 | 全语言 119 项 PASS | 是 |
| `logs/final-load-v115-console.log` | 2026-12-13 04:01 | 否 | 378 | 移除探针后的最终加载；`v1.17.0` | 是 |
| `logs/final-load-review-v115.log` | 2026-12-13 05:05 | 否 | 381 | 审查修正后干净加载；profile 就绪、无 `InitProfileId` 警告 | 是 |
| `logs/final-load-review-v111.log` | 2026-12-13 05:38 | 否 | 465 | v0.111.1 干净加载；profile 就绪、无本 Mod `InitProfileId` 警告 | 是 |
| `logs/autoslay-gate-v111-build.log` | 2026-12-13 05:19 | 否 | 1 | v0.111.1 测试门构建；0 错误 | 是 |
| `logs/maxhp-probe-v111-build.log` | 2026-12-13 05:20 | 否 | 1 | v0.111.1 最大生命值探针构建；0 错误 | 是 |
| `logs/help-probe-v111-build.log` | 2026-12-13 05:33 | 否 | 1 | v0.111.1 帮助探针构建；0 错误 | 是 |
| `logs/v111-autoslay-71501-stdout.log` | 2026-12-13 05:29 | 否 | 1040 | v0.111.1 完整跑局；Defect A10、49 层、29 场战斗、52 个来源 | 是 |
| `logs/maxhp-v111-71502-stdout.log` | 2026-12-13 05:32 | 否 | 505 | v0.111.1 最大生命值探针；`PASS=15 FAIL=0` | 是 |
| `logs/help-v111-stdout.log` | 2026-12-13 05:35 | 否 | 467 | v0.111.1 帮助探针；15 行/3 指标 PASS | 是 |
| `logs/maxhp-review-v115-stdout2.log` | 2026-12-13 04:48 | 否 | 718 | 审查修正后最大生命值探针；`PASS=15 FAIL=0` | 是 |
| `logs/help-review-v115-stdout.log` | 2026-12-13 04:50 | 否 | 523 | 审查修正后帮助探针；15 行/3 指标 PASS | 是 |
| `logs/all-languages-review-v115-stdout.log` | 2026-12-13 04:52 | 否 | 999 | 审查修正后全语言探针；119 项 PASS | 是 |
| `logs/check-release.log` | 2026-12-13 04:06 | 否 | 2 | 发布门禁 16/16 | 是 |
| `logs/check-release-review.log` | 2026-12-13 04:55 | 否 | 2 | 审查修正后发布门禁 21/21 | 是 |
| `logs/check-release-review2.log` | 2026-12-13 05:03 | 否 | 2 | 最终发布门禁 21/21 | 是 |
| `logs/verify-version.log` | 2026-12-13 04:06 | 否 | 1 | 版本检查 `version-ok 1.17.0` | 是 |
| `logs/check-help-legend.log` | 2026-12-13 04:06 | 否 | 1 | 图例静态门禁 15 行/14 色/13 语言 | 是 |
| `logs/check-help-legend-review.log` | 2026-12-13 04:55 | 否 | 1 | 审查修正后图例门禁 15 行/14 色/13 语言 | 是 |
| `logs/check-help-legend-review2.log` | 2026-12-13 05:03 | 否 | 1 | 最终图例门禁 15 行/14 色/13 语言 | 是 |

说明：探针目录的 `bin/`、`obj/` 与源码一起整目录登记。`logs/*-stdout.log` 是 AutoSlay 摘要输出；详细输出在对应 `*-console.log`。

## 变更记录

| 时间 | 变更 |
|---|---|
| 2026-11-29 00:10 | 建立 1.13.2 测试表；登记探针源码、构建、对齐运行与干净加载日志；1.9.2 至 1.13.1 分卷转入 `003-测试文件登记.md` |
| 2026-11-29 02:10 | 建立 1.13.3 Oracle 测试表；登记事件流探针、比对器、双版本构建与两次 v0.111.1 跑局 |
| 2026-11-29 03:05 | 建立 1.14.0 UI 测试表；登记双数值探针、双版本构建、2560×1440 卡牌/药水截图与最终窗口日志 |
| 2026-11-29 03:08 | 核对文档：分卷范围改为 1.13.2 至 1.14.0；修正安装加载日志与探针构建日志大小 |
| 2026-11-29 06:30 | 建立 1.14.1 UI 测试表；登记单行数值探针、双版本构建、2560×1440 顶栏/悬停截图与安装加载日志 |
| 2026-11-29 06:59 | 建立 1.14.2 测试表；登记紧凑布局探针、最长文本测量、双版本构建、2560×1440 截图与安装加载日志 |
| 2026-12-01 22:00 | 建立 1.15.4 测试表；登记按钮探针、双版本构建、探针运行与发布门禁日志 |
| 2026-12-01 22:17 | 建立 1.15.5 测试表；登记按钮探针、双版本构建、探针运行、门禁、版本检查与干净加载日志 |
| 2026-12-01 22:31 | 建立 1.15.6 测试表；登记按钮探针、双版本构建、探针运行、门禁、版本检查与干净加载日志 |
| 2026-12-13 03:01 | 建立 1.16.0 测试表；登记双版本构建、AutoSlay 测试门、完整跑局、帮助探针、静态门禁、安装加载、门禁与版本检查 |
| 2026-12-13 04:05 | 建立 1.17.0 测试表；登记最大生命值探针、图表/旧 JSON 验证、帮助探针、全语言探针、双版本构建与最终加载日志 |
| 2026-12-13 05:00 | 登记审查修正后的双版本构建、最大生命值/帮助/全语言复跑与 21/21 发布门禁 |
| 2026-12-13 05:40 | 登记 v0.111.1 完整跑局、最大生命值/帮助探针、测试门与干净加载 |
| 2026-12-14 22:14 | 建立 1.18.0 测试表；登记能力 hook/召唤探针、真实「唤起」路径、双版本构建、完整 AutoSlayer victory 与最终加载 |
| 2026-12-15 01:20 | 建立 1.19.0 测试表；登记奥斯提/图表/帮助探针、语言键检查、双版本构建、完整 AutoSlayer victory 与最终加载 |
| 2026-12-15 03:40 | 建立 1.20.0 测试表；登记 ReviewFixProbe 70/70、六轮探针日志、双版本构建、完整 AutoSlayer victory 与发布门禁 |
| 2026-12-15 04:33 | 登记最终 DLL 复测：能量恢复后的双版本构建、HelpProbe 独立重跑、独立审计探针 20/20、ReviewFixProbe 70/70 与完整 AutoSlayer victory；保留 run7 至 run10 与 final2 的失败/无效过程 |
