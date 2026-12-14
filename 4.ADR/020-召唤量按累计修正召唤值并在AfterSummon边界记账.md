# 召唤量按累计修正召唤值并在 Hook.AfterSummon 边界记账

- 状态：已接受
- 日期：2026-12-15
- 当时项目版本：1.20.0
- 相关文件：`9.SRC/src/Patches/CombatHistoryPatch.cs`（`OstySummonPatch`）、`9.SRC/src/Collection/CombatTracker.cs`、`9.SRC/src/Collection/ContributionMap.cs`、`1.PRD/001-项目范围与验收.md`、`6.SPEC/001-总体规范.md`、`5.SDD/002-采集与统计.md`、`5.SDD/003-补丁层.md`

## 背景

`PetSummoned` 在 1.19.0 实现为每次召唤取 `Hook.ModifySummonAmount` 的返回值并累加，但 RQ-049 与帮助文案把它写成「实际为奥斯提增加的最大生命值」。两者在首次召唤（初始最大生命值为 1）、死亡后复活（`SetMaxHp` 覆盖旧上限）和上限截断时并不相等。审阅报告 `3.DOCS/082-R` 的 P1-3 指出这处口径冲突，并建议采用「累计召唤量」。

同报告 P2-4 指出原实现依赖两条偶然条件：`OstyCmd.Summon` 是 async 方法，普通 Harmony postfix 在首次未完成 `await` 时执行；而 `Hook.ModifySummonAmount` 恰好在该方法同步前段被调用。`Hook.ModifySummonAmount` 也被卡牌预览 `SummonVar.UpdateCardPreview` 调用，和真实召唤共用同一个 Hook。复活路径在真正 `SetMaxHp` 之前就可能已经记账，异常或取消不会回滚。

1.19.0 仍保留 LIFO HP 栈，但生产路径的 `PetWasted` 早已改用 `Osty.CurrentHp`；栈没有消费者，形成第二套 HP 账本（P2-7）。

`OstyCmd.Summon` 的末尾会调用 `Hook.AfterSummon(combatState, choiceContext, summoner, amount)`，此时 `GainMaxHp`、`SetMaxHp`、`Heal` 与复活处理已经完成，`amount` 是经过 `Hook.ModifySummonAmount` 修正后的最终值。`Hook.AfterSummon` 本身是 async 方法，但它的 prefix 在调用入口同步执行，早于方法内任何 listener 的 await。

## 决策

1. `PetSummoned` 的对外语义定为**累计修正召唤值**：每次成功召唤时记录经过 `Hook.ModifySummonAmount` 修正后的 `amount` 整数部分，同一来源多次召唤累加。它不表示奥斯提当前最大生命值，不表示最大生命值的净增量，不保证等于最终最大生命值。首次召唤 6 点记 6，首召 1 点记 1，死亡后复活 6 点仍记 6。
2. 来源在 `OstyCmd.Summon` 的 prefix 捕获为**原始权重**，不再先按原请求量做一次整数分摊；`ModifySummonAmount` 可能把小数或 0 改成另一个实际值，最终只在 `Hook.AfterSummon` 分摊一次。
3. 实际值只在 `Hook.AfterSummon` 的 prefix 读取：先取出当前调用持有的待处理来源（只接受栈顶且 summoner 匹配的条目），再把最终 `amount` 按原始权重用最大余数法分摊并写入 `PetSummoned`。只处理本地玩家，实际值小于等于 0 时不记录。
4. 删除对 `Hook.ModifySummonAmount` 的 postfix 采集；预览调用不再进入召唤记账。`OstyCmd.Summon` 的 postfix 与 finalizer 只在调用没有到达 `Hook.AfterSummon` 时回收待处理条目；异常、取消或零值早退不得留下幽灵 `PetSummoned`。
5. `OstyCmd.Summon` 的失败判定边界是「是否到达 `Hook.AfterSummon`」。`Hook.AfterSummon` 之后 listener 抛异常时，HP 变更已经发生且我们的 prefix 已记账，记录保留；到达之前失败则不记，即使部分 HP 已改变。
6. 删除 LIFO HP 栈、无参 `OnOstyKilled()` 重载与相关清理方法；`PetWasted` 继续只使用 `OstyDeathPatch` 传入的 `Osty.CurrentHp`。

## 备选方案

### 改为记录实际最大生命值净增量

否决。首召 6 点相对初始 1 点的净增量是 5；首召 1 点是 0；死亡复活时把上限覆盖回 6，相对旧尸体的 40 点甚至是负数。这个口径无法表达「本场各来源累计召唤了多少」，也会让用户 6+32+2=40 的验收场景无法按来源相加，除非另造符号规则。

### 继续在 `Hook.ModifySummonAmount` 的 postfix 记录实际值

否决。该 Hook 被 UI 预览共用；它早于实际 HP 变更，不能证明召唤成功，也不能区分真实召唤与预览。原实现能工作依赖当前版本恰好先调用该 Hook。

### 给 `OstyCmd.Summon` 加普通 async postfix，在任务完成时读取 `SummonResult`

否决。Harmony 的普通 postfix 在首个未完成 `await` 时就执行，`__result` 是 `Task<SummonResult>` 而不是结果值；1.19.0 已因此失败过一次。

### 保留 LIFO HP 栈作为第二套账本

否决。栈没有生产消费者，且不考虑治疗、最大生命值变化和复活重置；继续维护会误导后续维护者把 `OnOstyKilled()` 无参重载接回生产，重新引入不准确的 `PetWasted`。

### 在异常时回滚 `PetSummoned`

否决。若 `Hook.AfterSummon` 已到达，HP 变更已经生效，召唤对玩家可见；回滚会漏记已经发生的召唤。若到达之前失败，则不记，避免幽灵记录。

## 后果

### 获益

- 召唤值口径与 ADR-018 的「累计实际召唤量」一致，用户 6+32+2=40 的场景可以按来源相加。
- 记录时点移到实际 HP 变更之后；UI 预览不再影响记账；异常或取消不会提前产生记录。
- 最终值只分摊一次，原请求量被 Modifier 改写（包括 0 或小数改为有效值）时仍能按原始来源权重正确分配。
- 删除第二套 HP 账本后，`PetWasted` 只有一个输入：击杀时的 `Osty.CurrentHp`。

### 代价

- 首召与复活时 `PetSummoned` 不等于最大生命值变化，帮助文案与验收必须按累计值解释。
- 首次召唤、死亡复活、异常清理与多来源权重需要额外测试。
- `OstyCmd.Summon` 在到达 `Hook.AfterSummon` 前失败或取消时，由 postfix 的「任务已完成」分支与 Task 续体回收待处理条目；finalizer 兜底补丁装拆/kickoff 层面的异常。若未来游戏改动 `OstyCmd.Summon` 的调用结构，需要重新核对。

### 下游规则

- 任何帮助文案、字段注释、验收用例不得再把 `PetSummoned` 写成「实际增加的最大生命值」或「当前最大生命值」。
- 不得恢复 `Hook.ModifySummonAmount` 的记账 postfix，也不得在 `OstyCmd.Summon` postfix 中读取 `SummonResult`。
- 新召唤来源必须在 `OstyCmd.Summon` prefix 中提供来源权重；最终分摊只能发生在 `Hook.AfterSummon`。
- `PetWasted` 不得读取任何召唤累计值或历史 HP 栈，只能使用击杀时的当前 HP。
- ADR-018 的指标拆分与旧数据聚合决策继续有效；其「实际增加的最大生命值」措辞与 `ModifySummonAmount` 取数方式由本 ADR 取代。
