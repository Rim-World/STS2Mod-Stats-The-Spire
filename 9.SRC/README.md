# Stats the Spire（本地维护版）

Slay the Spire 2 的纯离线统计 Mod。显示战斗贡献、个人生涯统计、怪物意图状态机、药水/卡牌掉落概率、问号房间概率与商店价格。

本仓库是基于作者公开源码的维护分支。本维护仓库新增与修改的代码按 MITNC-1.0（MIT + No Claude）许可发布；该许可基于 MIT 风格条款并排除 Anthropic, PBC 及其关联方，属于源码可用许可，不是 OSI 认可的开源许可。上游仓库未声明许可证，MITNC-1.0 授权不覆盖上游代码。许可证全文见 `LICENSE`。当前版本 1.20.0，同一 DLL 目标兼容游戏 v0.111.1 与 v0.115.0；v0.113.1 与 v0.114.0 只保留历史记录，不属于当前验收基线。本 Mod 代码不联网、不上传数据、不修改游戏平衡；硬依赖 `STS2-RitsuLib 0.6.21` 或更新兼容版本，RitsuLib 自身可能发送遥测。

## 功能

- 战斗结束后显示卡牌、遗物、药水、能力的伤害/格挡/抽牌贡献；默认不自动弹出，可在 RitsuLib 设置开启自动打开，或按 `Ctrl+F8` 手动切换。
- 贡献面板包含「本场战斗」与「本局汇总」两个标签页；1.17.0 起登记最大生命值增减，1.19.0 起把奥斯提吸收合并为防御区一条总计并新增独立「召唤」分区，1.20.0 把召唤口径统一为累计修正召唤值。
- 第三方能力 hook 与数值修改型手抽 hook 自动接入来源上下文；归因覆盖原版与已加载的第三方 `ModifyHandDraw`/`ModifyHandDrawLate` 实现。
- 个人生涯统计：胜率、死亡原因、路线、先古选项、Boss、卡牌与遗物。
- 生涯筛选：角色（含愚者）、进阶、最近对局数、对局模式。
- 怪物意图状态机悬停图；顶栏药水掉落与卡牌稀有度概率；问号房间遭遇概率与商店价格提示。
- RitsuLib 设置页；贡献面板默认 `Ctrl+F8`，可重绑定。
- 界面自动跟随游戏语言：英语、简体中文、繁体中文、日语、韩语、德语、法语、意大利语、西班牙语（西班牙/拉丁美洲）、巴西葡萄牙语、俄语、波兰语、印尼语。简体与繁体中文共用中文界面；土耳其语、泰语、阿拉伯语回退英语。

贡献归因、宠物吸收/损耗、最大生命值、自动出牌与手抽修正的详细规则见 `README_ZH.md`、`README_EN.md`；逐版本变化见 `CHANGELOG.md` 与 `../7.ChangeLog/005-版本日志.md`。

## 构建

前置条件：

- .NET SDK 9.0
- Slay the Spire 2 安装目录
- 游戏自带 `data_sts2_windows_x86_64` 下的 `sts2.dll`、`GodotSharp.dll`、`0Harmony.dll`
- NuGet 包 `STS2.RitsuLib.Compat.0.111.0 0.6.21`（`dotnet restore` 自动获取）

在项目根目录执行（也可以进入 `9.SRC` 后使用相对路径）：

```bash
dotnet build 9.SRC/sts2_statsthespire_local.csproj -c Release -p:STS2GameDir="<Slay the Spire 2 安装目录>"
```

`STS2GameDir` 必须指向包含 `data_sts2_windows_x86_64` 的游戏安装目录；省略时默认 `C:\Game\Steam\steamapps\common\Slay the Spire 2`。

输出为 `9.SRC/bin/Release/sts2_statsthespire_local.dll`。发布目录 `10.OUTPUT/<version>/` 包含：

- `manifest.json`
- `settings.cfg`
- `sts2_statsthespire_local.dll`
- `sts2_statsthespire_local.pck`（Mod 信息页封面）
- `README_ZH.md`、`README_EN.md`、`LICENSE`

`10.OUTPUT/1.20.0/` 另有 GitHub Release 使用的 ZIP 安装包 `sts2_statsthespire_local-1.20.0.zip`，顶层目录为 `sts2_statsthespire_local/`。

## 安装

先安装完整的 `STS2-RitsuLib` 模组文件夹到游戏的 `mods/`；只复制根 DLL 不足以加载设置页。RitsuLib 最低版本为 0.6.21。

从 GitHub Release 下载 `sts2_statsthespire_local-1.20.0.zip` 并解压到游戏的 `mods/`。压缩包只有一个顶层 `sts2_statsthespire_local/` 文件夹，已包含下列 7 个文件。`10.OUTPUT/1.20.0/sts2_statsthespire_local-1.20.0.zip` 是同一安装包的本地副本。

若逐个下载发布页的 7 个散文件，请在游戏的 `mods/sts2_statsthespire_local/` 中放入：

- `manifest.json`
- `sts2_statsthespire_local.dll`
- `sts2_statsthespire_local.pck`
- `settings.cfg`
- `README_ZH.md`、`README_EN.md`、`LICENSE`（文档与许可证）

启动游戏后，游戏按 manifest 依赖顺序先加载 RitsuLib，再加载本 Mod。缺少 PCK 时 Mod 仍可启动，但 Mod 信息页没有封面。

## 数据目录

`%AppData%/sts2_community_stats/`

- `contributions/{StartTime}_{seed}/`：每局独立的单场、汇总、中途快照和商店数据。
- `contributions/{seed}_*.json`：1.4.4 及更早的只读回退数据；不会自动移动或改名。超过 90 天且未被当前存档引用时，启动清理会删除。
- `cache/`：生涯统计缓存，可由本地历史记录重建。
- `mod_prefs.json`：用户设置。

## 兼容性与验证

- 单一构建：同一个 `sts2_statsthespire_local.dll` 目标兼容 v0.111.1 与 v0.115.0。
- 源码已通过 v0.111.1 与 v0.115.0 的 `sts2.dll` 编译，两份 Release DLL 哈希一致；v0.113.1 的旧编译结果只作历史记录。
- 1.20.0：v0.115.0 定向探针 70/70、完整 AutoSlayer 71401 victory；v0.111.1 定向探针 64 PASS / 0 FAIL / 4 SKIP、完整 AutoSlayer 完成 3 幕/49 层后由 max floor 保护主动放弃（非 victory，EXIT=0）。用户 2026-12-15 实机验收通过。
- 三条残余限制经用户确认维持现状，不阻断验收：继承官方 hook 的 6 个缺口只诊断；手抽分数修正逐项向上取整（实际抽牌只按整数验收）；抽象第三方基类与泛型定义不单独适配。真实亡灵契约师自然整局、`ModifyHandDrawLate` 自然样本、Loadout 真实设置页与多人来源隔离属于探索性覆盖缺口。详见 `../3.DOCS/084-R-1.20.0-v0.111.1运行验证与三条残余限制说明.md`。
- 不承诺与原 Workshop 包同时安装。

## 许可证与来源

源码基线来自 `https://github.com/reddots1453/STS2mod-Stats_the_Spire`，原作者为 `reddots1453`。本维护仓库新增与修改的代码按 [MITNC-1.0（MIT + No Claude）](https://github.com/the-shop/mitnc) 许可发布，许可证全文见 [LICENSE](LICENSE)。该许可基于 MIT 风格条款，排除了 Anthropic, PBC 及其关联方，并要求衍生作品保留相同的排除条款；它是源码可用许可，不是 OSI 认可的开源许可。上游仓库未声明许可证；`LICENSE` 的 MITNC-1.0 授权不覆盖上游代码。上游来源与作者署名保留。
