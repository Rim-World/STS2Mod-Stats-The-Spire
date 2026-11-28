# 输出产物登记

本目录保存构建出的 Mod 成品。变更历史由 git 与 Release 提供。

| 时间 | 名称 | 版本 | 大小 | 说明 |
|---|---|---|---|---|
| 2026-11-29 03:05 | `sts2_statsthespire_local.dll` | 1.14.0 | 576,512 字节 | 卡牌图标改金卡；顶栏显示普通/精英至少 1 张稀有概率；药水显示普通/精英概率；卡牌面板收紧；双版本构建 0 错误、7 个既有警告、哈希 `9db641825a2611c7286091eb5bf1314e0157923cea1737cf8b664c665186b51b`；UI 探针与 2560×1440 渲染截图 PASS；已安装；用户实机视觉未确认 |
| 2026-11-29 02:00 | `sts2_statsthespire_local.dll` | 1.13.3 | 572,416 字节 | 修复「明晰」药水后续抽牌归因：`ClarityPower` 每回合额外 +1 手抽归到 `CLARITY` 药水来源；v0.111.1 与 v0.114.0 Release 构建 0 错误、7 个既有警告、哈希 `af819e13959cc5bf4b5daabb25cdf4ee74db5d4fd620e9198bc73dca77f2b3d1`；v0.111.1 种子 1 Oracle 31 PASS、1 SKIP_EMPTY、0 DIFF；已安装；v0.114 运行未验证 |
| 2026-11-29 00:10 | `sts2_statsthespire_local.dll` | 1.13.2 | 571,904 字节 | 修复贡献图表行左右错位：统一缩进、名称、出牌次数与数值列；统计条随面板宽度重绘；卡牌、遗物、药水、子条与成本行边界一致；ChartAlignProbe 480/660/760 宽 29 行 PASS；v0.111.1 与 v0.114.0 Release 构建 0 错误、哈希 `7289a7a1e70434583b5d4dfc4830ce3e8ab112132e4cbb4b5327eb417104d86e`；用户 2026-11-29 视觉验收 PASS；v0.114 运行未验证 |
| 2026-11-28 21:02 | `sts2_statsthespire_local.dll` | 1.13.1 | 570,880 字节 | 删除失落鲁特琴重复能力上下文，`FoolContentPatch` 唯一注册；探针精确计数、真实来源、手动愚者/倾泻、数值与保存重载；v0.114.0 AutoSourceProbe 11/11 PASS；v0.113.1 主 Mod 加载、探针受环境阻塞；v0.111.1 仅构建；SHA-256 `9b5fb559fa20a71955048985010f5d3c4bc7f8330869f7a5fb12892c211a3d6c`；三版本 Release 构建 0 错误且哈希一致；安装后一次 `v1.13.1 initializing`、826 条绑定、458 个目标 |



当前 `10.OUTPUT` 只保留最近三个版本：1.13.2、1.13.3 与 1.14.0。1.13.1 已于 2026-11-29 移入回收站；1.12.0 与 1.13.0 此前因超出最近三个版本移入回收站。完整版本记录和构建信息见 `7.ChangeLog`、git 历史与 Release。

## 目录约定

- `10.OUTPUT/<version>/manifest.json`
- `10.OUTPUT/<version>/sts2_statsthespire_local.dll`
- `10.OUTPUT/<version>/README_ZH.md`
- `10.OUTPUT/<version>/README_EN.md`
- `10.OUTPUT/<version>/LICENSE`
- `10.OUTPUT/<version>/settings.cfg`
