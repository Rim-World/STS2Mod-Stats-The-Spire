# RQ-019 事件流 Oracle 补齐

- 计划编号：061-S
- 建立时间：2026-11-29 01:41
- 状态：已完成（1.13.3；v0.111.1 种子 1：31 PASS、1 SKIP_EMPTY、0 DIFF；发现并修复明晰药水抽牌；v0.114.0 仅构建）
- 目标版本：1.13.3（首次 Oracle 为 1.13.2；发现明晰药水抽牌缺口后修复）
- 游戏基准：v0.111.1
- 关联需求：RQ-019、AC-024
- 关联计划：020-G、049-M

## 1. 目标

用游戏自身的 `CombatHistory` 事件流，对当前 1.13.2 的 v0.111.1 完整 AutoSlay 跑局做逐场核对。重点补齐两项旧证据缺口：

1. 事件流 Oracle 与 Mod `combat_*.json` 的逐场对照。
2. `UNTRACKED` 格挡与事件流中“无归因上下文格挡”的对照。

## 2. 范围

- 复用 `CombatOracleProbe`，适配 1.13.2 与 v0.111.1。
- 增加格挡上下文、`AutoPlayedCount` 和无敌阶段字段。
- 改进比对脚本：伤害、格挡、出牌、额外抽牌、缺失战斗、`UNTRACKED` 格挡。
- 至少跑一局 v0.111.1 完整 AutoSlay；若种子不含事件战斗，追加事件战斗种子。
- 记录普通、精英、Boss、事件战斗、商店与战后治疗覆盖情况。
- 测试完成后移除探针与测试门，保留主 Mod 1.13.2。

## 3. 非目标

- 不修改主 Mod 的战斗统计规则，除非 Oracle 证明存在可复现的真实错误。
- 不逐来源拆分力量、易伤等修正份额；事件流不提供这项能力。
- 不做人工界面视觉验收。RQ-031 卡牌掉落面板由用户以后修改。

## 4. 方法

- 事件基准：`CombatManager.History`；伤害补充 `Hook.AfterDamageGiven`。
- Mod 基准：`%AppData%/sts2_community_stats/contributions/{StartTime}_{seed}/combat_*.json`。
- Oracle 输出：`%AppData%/sts2_community_stats/oracle/{StartTime}_{seed}/oracle_*.json`。
- 比对项：
  - 楼层集合与战斗文件数量。
  - 玩家对敌伤害。
  - 玩家实际消耗格挡。
  - 出牌次数与每张牌次数。
  - 非基础手抽与额外抽牌。
  - `UNTRACKED` 格挡与事件流无上下文格挡。
- 结果分级：PASS、DIFF、MISSING_MOD、MISSING_ORACLE。

## 5. 验收标准

- 探针在 v0.111.1 构建 0 错误、加载成功。
- 至少一局完整跑局产生 Oracle 与 Mod 战斗文件。
- 比对输出逐场结果、总量差异、缺失战斗与 `UNTRACKED` 格挡。
- 事件战斗结束路径有记录；无缺失战斗时写明覆盖情况。
- 报告写入 `3.DOCS`，同步 PRD、PLANS、TEST 与 TMP 登记。

## 6. 施工记录

| 时间 | 动作 | 结果 |
|---|---|---|
| 2026-11-29 01:41 | 建立计划；用户要求补齐 RQ-019；RQ-031 以后再做 | 进行中 |
| 2026-11-29 02:15 | 1.13.2 首跑发现第 39 层抽牌少 2；定位 `ClarityPower` 未记录；1.13.3 修复；种子 1 复测 31 PASS、1 SKIP_EMPTY、0 DIFF | 已完成 |
