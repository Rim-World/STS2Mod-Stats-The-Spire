# 数值修改型手抽 hook 使用逐模型增量适配器

- 状态：已接受
- 日期：2026-12-15
- 当时项目版本：1.20.0
- 相关文件：`9.SRC/src/Patches/HandDrawAutoPatch.cs`、`9.SRC/src/Collection/ContributionMap.cs`、`9.SRC/src/Collection/CombatTracker.cs`、`9.SRC/src/Collection/ContributionAllocation.cs`、`6.SPEC/001-总体规范.md`、`5.SDD/002-采集与统计.md`、`5.SDD/003-补丁层.md`

## 背景

第三方能力抽牌有两类实现。第一类在返回 `Task` 的 hook 内调用抽牌命令，来源上下文可以沿 `AsyncLocal` 覆盖实际抽牌。第二类重写 `decimal ModifyHandDraw(Player, decimal)` 或 `ModifyHandDrawLate`，只返回修改后的手抽数；游戏在 `Hook.ModifyHandDraw` 返回后才调用 `CardPileCmd.Draw`，此时能力 hook 的来源上下文已经结束。

1.18.0 的自动补丁只支持第一类。1.19.0 仍用手工类型白名单记录第二类，结果漏掉了原版遗物 `Pendulum`、负向修正，以及已加载的 `STS1Port`、Hermit、Koishi 等第三方实现。审阅报告 `3.DOCS/082-R` 将其列为 P1-1、P1-1b、P2-6b。

游戏 `Hook.ModifyHandDraw` 会依次调用所有 `AbstractModel` 监听者的 `ModifyHandDraw` 和 `ModifyHandDrawLate`，最后把结果交给 `CombatManager.SetupPlayerTurn`；实际抽牌数由 `CardPileCmd.DrawInternal` 对结果取上整（`Math.Ceiling`）。原版与第三方的 override 都是纯数值修改，不调用命令。

## 决策

手抽数值修正使用独立的逐模型适配器，不试图用来源上下文覆盖它：

1. 在战斗设置阶段扫描全部已加载程序集中的 `AbstractModel` 子类，为每个实例 override（`ModifyHandDraw` 与 `ModifyHandDrawLate`，`decimal (Player, decimal)`）安装 prefix、postfix 与 finalizer。原版与第三方使用同一机制，删除手抽的按类型白名单补丁。
2. 每个 override 记录带符号的上整增量 `ceil(result) - ceil(input)`；派生类调用 base 时，只记录最外层总增量。直接调用 override、不在 `Hook.ModifyHandDraw` 窗口内的调用不记账。
3. 增量的来源：`PowerModel` 按能力来源表的多来源权重记录；查不到时使用当前能力上下文、敌人 debuff 头来源，最后回退能力 ID。遗物、药水、卡牌使用自身 ID；其他模型使用 `Id` 与 `power` 类型。
4. 在 `Hook.ModifyHandDraw` 的 postfix 用最终的 `originalCardCount` 和结果结算实际额外牌数 `max(0, ceil(result) - ceil(originalCardCount))`。正负条目先求净额；负向只抵减正数池，不产生负 `CardsDrawn`；已知来源最多获得净额，超出已知净额的差额记 `UNTRACKED`。已发生的额外牌按最大余数法分配给正来源。
5. 实际抽牌阶段，`OnCardDrawn(true)` 以本次基础手抽数为阈值；超过计划但确实抽到的牌记 `UNTRACKED`。这样 `Innate` 或其他 Mod 在 `Hook.ModifyHandDraw` 之后提高抽牌数时，总数仍等于实际抽到的牌数。
6. 同一能力有多个来源时，数值修正按来源记录权重用最大余数法分摊；effect hook 内逐张抽牌时，按来源记录量组成的加权票序列轮转分配每张牌。
7. 自动补丁诊断输出已扫描 override 数、已安装、失败、共享补丁与耗时；失败项在下次战斗设置时重试。

## 备选方案

### 继续补充类型白名单

否决。每出现一个新 Mod、一次类型重命名或一次版本改动就要改表；1.19.0 的 `Pendulum` 漏计已经证明只靠白名单不可维护。

### 只补 `Hook.ModifyHandDraw` 的最终返回值

否决。该层只能看到最终总增量，无法知道每个来源分别贡献多少，也无法区分多来源能力与正负修正；把总额记给首个来源或全部记 `UNTRACKED` 都不符合来源归因目标。

### 给 `AbstractModel` 基类或只给 `ModifyHandDraw` 基方法打补丁

否决。C# 虚分派直接进入实际 override，基类补丁不会执行；逐个 override 安装才能看到每个模型的返回值。

### 在旧白名单上追加第三方类型

否决。白名单逻辑已经漏掉原版 `Pendulum`、负向修正与多个已加载第三方类型；继续扩展仍不是通用机制。

### 删除手抽数值统计，只保留 Task hook 抽牌

否决。`STS1Port` 的钢之残暴、Hermit 的 `FatalDesirePower` 与多款遗物都通过数值修改抽牌；放弃这类统计会直接漏掉玩家实际多抽的牌。

## 后果

### 获益

- `Pendulum`、`Fiddle`、`BigMushroom`、`MindRot`、`Amnesia`、`STS1Port` 的 `Sts1BrutalityPower`、Hermit 的 `FatalDesirePower` 等原版与第三方实现进入同一统计路径。
- 正负手抽同场时按净额分配，不再把负向修正丢掉；实际多抽的牌数可以完全对账。
- 多来源数值修正和 effect hook 抽牌都能按来源记录量分摊，不再把全部牌记给第一个来源。
- 新增类型只要在战斗前加载并 override 这两个方法，就会在战斗设置时自动接入。

### 代价

- 首次战斗设置会增加一次全程序集扫描与若干 Harmony 补丁；当前环境实测约 130–150 毫秒。
- 依赖 `ModifyHandDraw`/`ModifyHandDrawLate` 的签名；游戏升级若改签名，补丁会记录失败并跳过，不影响战斗，但会漏计，需要维护者按新签名适配。
- 统计的是“相对本次 `originalCardCount` 的额外牌”。若其他 Mod（如 Loadout）改写基础手抽数，来源占比按修改后的基础数计算。
- `ModifyHandDraw` 没有 `Task` 返回值，来源上下文不参与；它只记录计划增量，不直接观察实际抽牌。实际抽牌以 `OnCardDrawn(true)` 为准。

### 下游规则

- 不得重新添加手抽修正的按类型白名单补丁；新增手抽机制时先判断是 effect hook 还是 value-modifier hook，再决定接入方式。
- 保持 `Hook.ModifyHandDraw` 的 prefix/postfix/finalizer 成对存在；结算必须使用最终 `originalCardCount` 与 `Math.Ceiling` 口径。
- `PendingHandDrawNet` 在结算前可以带符号；只有结算后的正数计划才能被 `OnCardDrawn(true)` 消费。
- 实际额外牌数必须等于所有来源 `CardsDrawn` 与 `UNTRACKED.CardsDrawn` 之和；手牌上限截断时只按实际抽到的牌计数。
- 非卡牌/非遗物/非药水模型当前映射为 `power` 来源类型；名称查表可能回退内部 ID，这是已知显示限制，不影响数值归属。
- 继承自官方能力、但第三方类型没有 override 的 Task hook 不在自动接入范围；`PowerHookAutoPatcher` 会把这类缺口列入诊断，由显式登记表维护。
