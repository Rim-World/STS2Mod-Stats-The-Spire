# Stats the Spire 维护项目

本仓库维护 Slay the Spire 2 的本地统计 Mod「Stats the Spire」。当前版本为 1.20.0，目标兼容游戏 v0.111.1（正式版）与 v0.115.0（beta）；v0.113.1 与 v0.114.0 只保留历史记录，不属于当前验收基线。硬依赖 `STS2-RitsuLib 0.6.21` 或更新兼容版本。本 Mod 代码不发起网络请求；RitsuLib 自身可能发送遥测。

## 当前状态

- 最新成品在 `10.OUTPUT/1.20.0/`，包含 DLL、PCK、manifest、settings、README 与 LICENSE，以及 GitHub Release 使用的 `sts2_statsthespire_local-1.20.0.zip` 安装包。
- 1.20.0 完成手抽数值修正的通用采集、奥斯提累计召唤值记账、自动补丁诊断与旧数据共享展示。本版累积包含 1.16.0 至 1.19.0 的 v0.115.0 兼容、最大生命值统计、名称本地化、第三方能力来源与召唤分区。
- v0.111.1 与 v0.115.0 的 Release 构建均为 0 错误，DLL SHA-256 一致。v0.115.0 探针 70/70，完整 AutoSlayer 71401 为 victory；v0.111.1 探针 64 PASS / 0 FAIL / 4 SKIP，完整 AutoSlayer 完成 3 幕、49 层后由 max floor 保护主动放弃（非 victory，EXIT=0）。
- 用户于 2026-12-15 实机验收帮助面板、战斗贡献面板及全部显示项目与归因内容，通过验收；RQ-043 至 RQ-049 已验收。
- 三条残余限制经用户确认维持现状，不阻断验收。真实亡灵契约师自然整局、`ModifyHandDrawLate` 自然样本、Loadout 真实设置页与多人来源隔离属于探索性覆盖缺口，详见 `3.DOCS/084-R`。
- GitHub Release `v1.20.0` 已发布：<https://github.com/Rim-World/STS2Mod-Stats-The-Spire/releases/tag/v1.20.0>。发布与文档修正记录见 `3.DOCS/085-R`。2026-12-17 增补 ZIP 安装包并更新 README 与 Release 说明，见 `3.DOCS/087-R`。Steam 创意工坊已由维护者自行发布（用户 2026-12-15 确认）。

## 文档导航

| 目录 | 内容 |
|---|---|
| `1.PRD/` | 需求、范围、验收 |
| `2.PLANS/` | 施工计划 |
| `3.DOCS/` | 调查结论、测试报告与证据 |
| `4.ADR/` | 技术取舍记录 |
| `5.SDD/` | 系统内部设计 |
| `6.SPEC/` | 对外规范 |
| `7.ChangeLog/` | 版本开发日志 |
| `8.TEST/` | 测试工具、日志与报告 |
| `9.SRC/` | 源码、构建文件与维护说明 |
| `10.OUTPUT/` | 构建产物与输出登记 |
| `TMP/` | 临时文件登记 |
| `TOOLS/` | 工具登记 |

用户说明在 `9.SRC/README_ZH.md` 与 `9.SRC/README_EN.md`；Steam 与 GitHub 使用的 Mod 描述在 `description/`。历史版本记录见 `7.ChangeLog/` 与 `9.SRC/CHANGELOG.md`。

## 快速构建

前置条件：.NET SDK 9.0、游戏安装目录，以及可还原的 `STS2.RitsuLib.Compat.0.111.0` 0.6.21 NuGet 包。

```bash
dotnet build 9.SRC/sts2_statsthespire_local.csproj -c Release -p:STS2GameDir="<Slay the Spire 2 安装目录>"
```

详细步骤、安装方式和源码结构见 `9.SRC/README.md`。

## 来源与授权

源码基线：`https://github.com/reddots1453/STS2mod-Stats_the_Spire`。原作者为 `reddots1453`。本维护仓库新增与修改的代码按 [MITNC-1.0（MIT + No Claude）](https://github.com/the-shop/mitnc) 许可发布，许可证全文见 [LICENSE](LICENSE)。该许可基于 MIT 风格条款，排除了 Anthropic, PBC 及其关联方，并要求衍生作品保留相同的排除条款；它是源码可用许可，不是 OSI 认可的开源许可。上游仓库未声明许可证，MITNC-1.0 授权不覆盖上游代码。上游来源与作者署名保留。
