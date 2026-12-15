# 输出产物登记

本目录保存构建出的 Mod 成品。变更历史由 git 与 Release 提供。

| 时间 | 名称 | 版本 | 大小 | 说明 |
|---|---|---|---|---|
| 2026-12-15 03:30 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.20.0 | DLL 856,576 字节；PCK 704,440 字节 | 按 082-R 审阅修复：手抽数值修正覆盖原版与第三方 `ModifyHandDraw`/`ModifyHandDrawLate`，正负净额与多来源；`PetSummoned` 改为累计修正召唤值并在 `Hook.AfterSummon` 记账；`SicEmPower` 来源解析；删除 LIFO HP 栈；自动补丁失败重试与共享/继承诊断；旧数据共享展示视图；v0.111.1/v0.115.0 构建哈希一致；DLL SHA-256 `dd7a412b60582ef497d62d150d210e82ebec3fad1ec4a4406d768fbdc4b3e6b4`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；v0.115.0 探针 70/70；完整 AutoSlayer 71401 victory、Defect、3/3 幕、49 层、EXIT=0；v0.111.1 后续运行验证通过（加载、定向探针、完整 AutoSlayer 完成 3 幕/49 层，49 层 AutoSlay max floor 主动放弃，非 victory；详见 `3.DOCS/084-R`）；用户 2026-12-15 07:46 实机完整验收帮助面板、战斗贡献面板及全部显示项目与归因内容通过；功能提交 `d63a32e3c893d17d714df1d8bbc009e40da9dc35`；验收与回填文档提交 `e5b6edebe8a44d4741fe7225858bef9f5e0c3fcf`；文档复核与发布提交 `45b5aa5991544aa7148e3d48289847f468df2d1b`；GitHub Release `v1.20.0` 已于 2026-12-15 08:39 发布：https://github.com/Rim-World/STS2Mod-Stats-The-Spire/releases/tag/v1.20.0；7 个资产与目录一致；Steam 由维护者发布 |
| 2026-12-15 01:21 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.19.0 | DLL 849,408 字节；PCK 704,440 字节 | 奥斯提吸收汇总为防御区一条总计；新增独立「召唤」分区，按卡牌、遗物、药水与能力展示累计修正召唤值（1.19.0 文案口径为实际最大生命值增加，1.20.0 已统一口径与帮助文案）；旧 JSON 父条余量与子条分部相加且不改写旧文件；v0.111.1/v0.115.0 构建哈希一致；DLL SHA-256 `e18691c8f790df8ad99db5cd8f1501c94f9f828b5fd09e840cab3107324cc8bc`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；v0.115.0 探针 28/28、图表探针 PASS、帮助探针 PASS、完整 AutoSlayer victory；v0.111.1 仅构建、1.19.0 成品未运行（v0.111.1 兼容由 1.20.0 覆盖）；功能提交 `b38ac7ac0470d617b764675ca491faea4d5c3709`，成品提交 `69e69aeb0bf4e916f89920d1aa942d7af2abefde`；内部版本，未发布 GitHub Release；用户 2026-12-15 实机验收召唤与防御显示通过 |
| 2026-12-14 22:14 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.18.0 | DLL 842,752 字节；PCK 704,440 字节 | 第三方 Mod 能力 hook 自动接入来源上下文；观者「猛虎下山」抽牌不再进入 `UNTRACKED`；能力来源的奥斯提召唤与药水/多来源分摊；v0.111.1/v0.115.0 构建哈希一致；DLL SHA-256 `5e43a6a4fb80553df2ea952c0685554c7c2f82b31cac97956fa7907232e3d61a`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；v0.115.0 探针 15/15、完整 AutoSlayer victory；v0.111.1 仅构建、1.18.0 成品未运行（后续 1.20.0 已在 v0.111.1 验证）；内部版本，未发布 GitHub Release；用户 2026-12-15 实机验收归因内容通过 |
| 2026-12-14 20:09 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.17.1 | DLL 840,192 字节；PCK 704,440 字节 | 黯淡匕首来源名称解析三档标题；聚合行显示「黯淡匕首」；官方 718 卡、事件 32、无色 138、先古 21 名称失败 0；图表名称行 PASS；v0.111.1/v0.115.0 构建哈希一致；DLL SHA-256 `cd74aae340cbe28cf1e84a81941b12f14d2f729c6a1d2e1457c64824cd2d1198`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；内部版本，未发布 GitHub Release；用户 2026-12-15 实机验收贡献面板显示项目通过 |
| 2026-12-13 05:00 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.17.0 | DLL 840,192 字节；PCK 704,440 字节 | 最大生命值增减统计；治疗保留实际回血；`SetMaxHp` 实际负变化；图表 `+N / -N`；旧 JSON 默认 0；v0.115.0 探针 15/15、全语言 119 项 PASS；v0.111.1 仅构建；发布门禁 21/21；DLL SHA-256 `643dbd93eadf24a3198881105b51988f4b9f22863178901fca0dcf57117587ea`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；内部版本，未发布 GitHub Release；用户 2026-12-15 实机验收最大生命值显示通过 |
| 2026-12-13 03:01 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.16.0 | DLL 820,224 字节；PCK 704,440 字节 | 适配 v0.115.0 与 RitsuLib 0.6.21；启动无 `InitProfileId` 警告；帮助图例 15 类；双版本构建 0 错误、7 个既有警告；DLL SHA-256 `4982ac6504970047a5f4df7dd10f5c0cf89c41e67d1df195d824b775df2c3846`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；内部版本，未发布 GitHub Release；用户 2026-12-15 实机验收帮助面板通过 |
| 2026-12-01 22:31 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.15.6 | DLL 808,448 字节；PCK 704,440 字节 | 历史入口按钮 `224×64`→`210×58`，内容边距 `4`→`2`，字号 33 与位置不变；双版本构建 0 错误、7 个既有警告；DLL SHA-256 `a98eae98097f3af68b9eeb4973c2e8c1789edee734cb276bef306601513920be`；按钮探针 PASS；门禁 16/16；用户视觉确认；Steam 与 GitHub Release `v1.15.6` 已发布 |
| 2026-12-01 22:16 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.15.5 | DLL 807,936 字节；PCK 704,440 字节 | 历史入口按钮 `280×67.5`→`224×64`，字号 33 与位置不变；双版本构建 0 错误、7 个既有警告；DLL SHA-256 `a2e284a65549e184be065745ee02066e1c47135a9bdf318a30969f9e05f5070b`；按钮探针 PASS；门禁 16/16；用户视觉未验证 |
| 2026-12-01 22:01 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.15.4 | DLL 807,936 字节；PCK 704,440 字节 | 历史入口按钮 `350×75`→`280×67.5`，字号 33 与位置不变；双版本构建 0 错误、7 个既有警告；DLL SHA-256 `5f62d7ef7314b051715094772562f76cadc567a5056fb38dd763b56a6ea205e7`；按钮探针 PASS；门禁 16/16；用户视觉未验证 |
| 2026-11-30 04:15 | `sts2_statsthespire_local.dll` + `sts2_statsthespire_local.pck` | 1.15.3 | DLL 807,936 字节；PCK 704,440 字节 | Mod 信息作者两行；新增 1024×1024 方形封面 PCK；双版本构建 0 错误、7 个既有警告；DLL SHA-256 `eea380f8c71daae845fc9f27ac111d6fab0ba71aadc068b7bd80fb4857f06722`；PCK SHA-256 `a1be2a7b60b6651d46bf5e72e3e9fab62069fdb88f371eebcca39b597938021f`；游戏加载 PCK 并显示 `v1.15.3 initializing`；门禁 16/16；GitHub Release `v1.15.3`；用户 2026-11-30 确认游戏内 Mod 信息页并完成 Steam 发布 |
| 2026-11-30 00:07 | `sts2_statsthespire_local.dll` | 1.15.2 | 807,936 字节 | 贡献面板自动打开默认关闭；一般更新不覆盖用户设置；按用户明确要求把本机偏好重置为全部默认值；双版本构建 0 错误、7 个既有警告；SHA-256 `434b3fd83d556827758737398dbba83ff25abbb73c7ea9ac18c097b7d8496d39`；安装前后偏好哈希不变；安装后 `v1.15.2 initializing`、827/459、`Ctrl+F8` 注册；门禁 12/12；用户 2026-11-30 视觉验收 PASS；v0.114.0 完整 AutoSlay 28/28 PASS |
| 2026-11-29 23:39 | `sts2_statsthespire_local.dll` | 1.15.1 | 807,936 字节 | 设置页 13 套语言说明删除语言数量与语言名单；贡献面板自动打开默认开启，当前用户偏好改为 `true`；双版本构建 0 错误、7 个既有警告；SHA-256 `0a544a5130fba8282d2e65b95944dc731484aa35df73117cec941974e951fe9e`；安装后 `v1.15.1 initializing`、827/459、`Ctrl+F8` 注册；门禁 12/12；用户实机视觉未确认 |
| 2026-11-29 21:59 | `sts2_statsthespire_local.dll` | 1.15.0 | 812,032 字节 | 新增 11 套界面语言：日语、韩语、德语、法语、意大利语、卡斯蒂利亚西班牙语、拉丁美洲西班牙语、巴西葡萄牙语、俄语、波兰语与印尼语；专名读取游戏 v0.114.0 官方本地化；土耳其语、泰语、阿拉伯语回退英文；双版本构建 0 错误、7 个既有警告；SHA-256 `c613b5116db00790faf39df9c4940b9f03ff46386acb65ec067ae2de3816efe0`；119 项全语言探针与 11 张 2560×1440 截图 PASS；安装后 `v1.15.0 initializing`、756 条绑定、423 个目标、`Ctrl+F8` 注册；用户 2026-11-29 实机验收 PASS |

当前 `10.OUTPUT` 含 1.15.0 至 1.20.0。超过三个版本的目录仍保留，清理前等待用户许可。

1.16.0 至 1.19.0 为内部版本，未单独发布 GitHub Release；其中 1.16.0 有本地标签，1.17.0、1.17.1、1.18.0 与 1.19.0 未单独打标签。v1.20.0 为 v1.15.6 之后的首个 GitHub Release，累计包含这些版本的改动；Steam 由维护者发布。

## 目录约定

- `10.OUTPUT/<version>/manifest.json`
- `10.OUTPUT/<version>/sts2_statsthespire_local.dll`
- `10.OUTPUT/<version>/sts2_statsthespire_local.pck`
- `10.OUTPUT/<version>/README_ZH.md`
- `10.OUTPUT/<version>/README_EN.md`
- `10.OUTPUT/<version>/LICENSE`
- `10.OUTPUT/<version>/settings.cfg`
