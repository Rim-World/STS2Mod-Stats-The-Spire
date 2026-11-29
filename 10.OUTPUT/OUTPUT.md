# 输出产物登记

本目录保存构建出的 Mod 成品。变更历史由 git 与 Release 提供。

| 时间 | 名称 | 版本 | 大小 | 说明 |
|---|---|---|---|---|
| 2026-11-29 08:07 | `sts2_statsthespire_local.dll` | 1.14.3 | 577,536 字节 | 药水标题改为「下一场战斗药水掉落概率」；说明统一「掉落」并补全「未掉落则 +10 个百分点」；卡牌额外组说明改为「未记入本组」；双版本构建 0 错误、7 个既有警告；SHA-256 `4c6ef4d53227b5d24f6b1b06b1ebae12dfabaa9cb3a1f59ceaf368625d3adcb8`；UI 探针、三张 2560×1440 截图与安装加载 PASS；用户实机视觉未确认 |
| 2026-11-29 06:58 | `sts2_statsthespire_local.dll` | 1.14.2 | 577,536 字节 | 顶栏文本宽 144、行宽 202、两项间距 6、组前留白 24；药水悬停增加保底说明；双版本构建 0 错误、7 个既有警告；SHA-256 `0402ef55f480e9272e78cb75f821438c98d858f26506d0fc0e7247f66fc97434`；UI 探针与 2560×1440 截图 PASS；用户实机视觉未确认 |
| 2026-11-29 06:30 | `sts2_statsthespire_local.dll` | 1.14.1 | 576,512 字节 | 顶栏卡牌/药水改为单行纯数值 `普通% / 精英%`；移除顶栏汉字；固定 248 单位宽、20 号字；双版本构建 0 错误、7 个既有警告；SHA-256 `176739baa3c11af84f57a19b8f4658ba8a25dcd2c9b47934ea0dd9f7fd9c6864`；UI 探针、布局截图和安装加载 PASS；用户实机视觉未确认 |

当前 `10.OUTPUT` 只保留最近三个版本：1.14.1、1.14.2 与 1.14.3。1.14.0 与更早版本已按保留策略移入 TMP；历史记录见 `7.ChangeLog`、git 历史与 Release。

## 目录约定

- `10.OUTPUT/<version>/manifest.json`
- `10.OUTPUT/<version>/sts2_statsthespire_local.dll`
- `10.OUTPUT/<version>/README_ZH.md`
- `10.OUTPUT/<version>/README_EN.md`
- `10.OUTPUT/<version>/LICENSE`
- `10.OUTPUT/<version>/settings.cfg`
