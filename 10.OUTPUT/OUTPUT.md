# 输出产物登记

本目录保存构建出的 Mod 成品。变更历史由 git 与 Release 提供。

| 时间 | 名称 | 版本 | 大小 | 说明 |
|---|---|---|---|---|
| 2026-11-30 00:07 | `sts2_statsthespire_local.dll` | 1.15.2 | 807,936 字节 | 贡献面板自动打开默认关闭；一般更新不覆盖用户设置；按用户明确要求把本机偏好重置为全部默认值；双版本构建 0 错误、7 个既有警告；SHA-256 `434b3fd83d556827758737398dbba83ff25abbb73c7ea9ac18c097b7d8496d39`；安装前后偏好哈希不变；安装后 `v1.15.2 initializing`、827/459、`Ctrl+F8` 注册；门禁 12/12；用户 2026-11-30 视觉验收 PASS；v0.114.0 完整 AutoSlay 28/28 PASS |
| 2026-11-29 23:39 | `sts2_statsthespire_local.dll` | 1.15.1 | 807,936 字节 | 设置页 13 套语言说明删除语言数量与语言名单；贡献面板自动打开默认开启，当前用户偏好改为 `true`；双版本构建 0 错误、7 个既有警告；SHA-256 `0a544a5130fba8282d2e65b95944dc731484aa35df73117cec941974e951fe9e`；安装后 `v1.15.1 initializing`、827/459、`Ctrl+F8` 注册；门禁 12/12；用户实机视觉未确认 |
| 2026-11-29 21:59 | `sts2_statsthespire_local.dll` | 1.15.0 | 812,032 字节 | 新增 11 套界面语言：日语、韩语、德语、法语、意大利语、卡斯蒂利亚西班牙语、拉丁美洲西班牙语、巴西葡萄牙语、俄语、波兰语与印尼语；专名读取游戏 v0.114.0 官方本地化；土耳其语、泰语、阿拉伯语回退英文；双版本构建 0 错误、7 个既有警告；SHA-256 `c613b5116db00790faf39df9c4940b9f03ff46386acb65ec067ae2de3816efe0`；119 项全语言探针与 11 张 2560×1440 截图 PASS；安装后 `v1.15.0 initializing`、756 条绑定、423 个目标、`Ctrl+F8` 注册；用户 2026-11-29 实机验收 PASS |

当前 `10.OUTPUT` 含 1.15.0、1.15.1 与 1.15.2。1.14.3 与 1.14.4 已按用户 2026-11-30 许可移入回收站；更早版本已按保留策略移入 TMP；历史记录见 `7.ChangeLog`、git 历史与 Release。

## 目录约定

- `10.OUTPUT/<version>/manifest.json`
- `10.OUTPUT/<version>/sts2_statsthespire_local.dll`
- `10.OUTPUT/<version>/README_ZH.md`
- `10.OUTPUT/<version>/README_EN.md`
- `10.OUTPUT/<version>/LICENSE`
- `10.OUTPUT/<version>/settings.cfg`
