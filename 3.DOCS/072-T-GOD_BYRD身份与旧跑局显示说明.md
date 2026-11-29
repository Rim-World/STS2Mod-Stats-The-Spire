# GOD_BYRD 身份与旧跑局显示说明

- 日期：2026-11-30 02:28
- 类型：T（任务知识）
- 关联：`3.DOCS/071-R-1.15.2-v0.111.1完整运行时验证.md`

## 1. 结论

`GOD_BYRD` 不是敌人，也不是未知的调试项。它是事件卡「异鸟猛击」的内部 ID；英文名 `God Byrd`。

这张牌不在普通卡池，所以平时想不起名字是正常的。它由遗物「小异鸟」把「异鸟扑击」变化而来。

## 2. 卡牌数据

| 项目 | 内容 |
|---|---|
| 内部 ID | `GOD_BYRD` |
| 中文名 | 异鸟猛击 |
| 英文名 | God Byrd |
| 类型 | 技能 |
| 稀有度 | 事件 |
| 费用 | 0 |
| 基础效果 | 下个回合开始时，对所有敌人造成 30 点伤害 |
| 升级效果 | 伤害 +10，变为 40 点 |

证据：

- 名称与描述：`STS2-Reference/4.STS2-113.1Reference/localization/zhs/cards.json:572-573`
- 基础伤害 30、升级 +10：`STS2-Reference/5.STS2-114Reference/decompiled/MegaCrit.Sts2.Core.Models.Cards/GodByrd.cs:12-29`
- 遗物「小异鸟」`BYRDINE` 把「异鸟扑击」`BYRD_SWOOP` 变化为「异鸟猛击」：`STS2-Reference/5.STS2-114Reference/decompiled/MegaCrit.Sts2.Core.Models.Relics/Byrdine.cs:54-69`
- 遗物中文说明：`STS2-Reference/5.STS2-114Reference/localization/zhs/relics.json:130-132`

## 3. 27 日真实跑局

- 记录目录：`C:/Users/13167/AppData/Roaming/sts2_community_stats/contributions/1795731691_AEVRQD799AL3`
- `meta.json`：游戏 `v0.114.0`，Mod `1.10.0`，种子 `AEVRQD799AL3`
- 存档：储君，进阶 10，胜利，49 层
- `summary.json`：`GOD_BYRD`，来源类型 `card`，打出 20 次，归因伤害 765
- 逐场伤害合计：120 + 120 + 208 + 3 + 30×5 + 74 + 90 = 765

这些数字与截图中的 `GOD_BYRD ×20`、`765` 一致。统计值正确。

## 4. 为什么显示成内部 ID

当前游戏是 v0.111.1；这张记录来自 v0.114.0。

- v0.111.1 的参考资料中没有 `GOD_BYRD` 条目。
- v0.114.0 才有「异鸟猛击」的名称和卡牌数据。
- `NameLookup` 找不到名称时会原样返回内部 ID；图表因此显示 `GOD_BYRD`。

所以，这是跨版本查看旧记录时的名称回退，不是伤害归因错误。若在 v0.114.0 中查看同一条记录，名称应为「异鸟猛击」。该界面结果本轮未实机复测，只做了源码与数据核对。

## 5. 172 与 154 的计数

`172` 与 `154` 是 v0.114.0 旧数据中“已消耗的无来源格挡点数”，不是楼层数。两者相差 18 点；实际不一致的楼层是 8 个，明细见 `3.DOCS/071-R-1.15.2-v0.111.1完整运行时验证.md` 第 10 节。

## 6. 处理状态

- 不修改主 Mod。
- 不改变统计值。
- 如果以后希望旧版本记录在低版本游戏中也能显示中文名，需要为旧版缺失卡牌增加静态名称表；这属于跨版本显示兼容，不是本轮统计修复。
- 本次分析提交：`a44ad5e3cbcddf636f3a77c32dd478a7841b55d8`。
