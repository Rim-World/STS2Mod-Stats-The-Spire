# 输出产物登记

本目录保存构建出的 Mod 成品。变更历史由 git 与 Release 提供。

| 时间 | 名称 | 版本 | 大小 | 说明 |
|---|---|---|---|---|
| 2026-11-29 06:30 | `sts2_statsthespire_local.dll` | 1.14.1 | 576,512 字节 | 顶栏卡牌/药水改为单行纯数值 `普通% / 精英%`；移除顶栏汉字；固定 248 单位宽、20 号字；双版本构建 0 错误、7 个既有警告；SHA-256 `176739baa3c11af84f57a19b8f4658ba8a25dcd2c9b47934ea0dd9f7fd9c6864`；UI 探针、布局截图和安装加载 PASS；用户实机视觉未确认 |
| 2026-11-29 03:05 | `sts2_statsthespire_local.dll` | 1.14.0 | 576,512 字节 | 卡牌图标改金卡；顶栏显示普通/精英至少 1 张稀有概率；药水显示普通/精英概率；卡牌面板收紧；双版本构建 0 错误、7 个既有警告、哈希 `9db641825a2611c7286091eb5bf1314e0157923cea1737cf8b664c665186b51b`；UI 探针与 2560×1440 渲染截图 PASS；已安装；用户实机视觉未确认 |
| 2026-11-29 02:00 | `sts2_statsthespire_local.dll` | 1.13.3 | 572,416 字节 | 修复「明晰」药水后续抽牌归因：`ClarityPower` 每回合额外 +1 手抽归到 `CLARITY` 药水来源；v0.111.1 与 v0.114.0 Release 构建 0 错误、7 个既有警告、哈希 `af819e13959cc5bf4b5daabb25cdf4ee74db5d4fd620e9198bc73dca77f2b3d1`；v0.111.1 种子 1 Oracle 31 PASS、1 SKIP_EMPTY、0 DIFF；已安装；v0.114 运行未验证 |



当前 `10.OUTPUT` 只保留最近三个版本：1.13.3、1.14.0 与 1.14.1。1.13.2 与更早版本已按保留策略移入回收站；历史记录见 `7.ChangeLog`、git 历史与 Release。

## 目录约定

- `10.OUTPUT/<version>/manifest.json`
- `10.OUTPUT/<version>/sts2_statsthespire_local.dll`
- `10.OUTPUT/<version>/README_ZH.md`
- `10.OUTPUT/<version>/README_EN.md`
- `10.OUTPUT/<version>/LICENSE`
- `10.OUTPUT/<version>/settings.cfg`
