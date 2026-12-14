# 第三方能力 hook 在战斗开始时自动接入来源上下文

- 状态：被 ADR-021 取代（跳过策略与扫描范围部分）
- 日期：2026-12-14
- 当时项目版本：1.18.0
- 相关文件：`9.SRC/src/Patches/PowerHookContextPatcher.cs`、`9.SRC/src/Patches/PowerHookAutoPatch.cs`、`9.SRC/src/Patches/CombatLifecyclePatch.cs`、`9.SRC/src/Patches/CombatHistoryPatch.cs`

## 背景

贡献统计依赖能力 hook 的临时来源上下文。此前 `PowerHookContextPatcher.PatchAll` 在编译期逐个登记原版能力类型及其方法。这个表无法覆盖第三方 Mod 在运行时加载的能力。

实测观者 Mod 的「猛虎下山」（`RushdownPower`）在 `AfterCardChangedPiles` 中抽牌。该 hook 不在登记表中，因此抽牌落到 `UNTRACKED`。用户要求不是只补这一张牌，而是覆盖这一类第三方能力效果。

`AbstractModel` 的 hook 是虚方法。只在基类或 `Hook` 分发处打补丁时，实际执行的是 Mod 重写方法，补丁不会自动进入该重写方法。

## 决策

在每次战斗设置阶段，遍历 `ModelDb.AllPowers` 中类型程序集不等于游戏主程序集的 PowerModel；对这些类型自身声明的、重写 `AbstractModel` 虚方法的 `Task` hook 自动安装现有的 `PowerHookContextPatcher.SetPowerContext` / `ClearPowerContext`。

自动补丁只处理第三方能力。原版能力继续使用现有显式登记表，避免改变已验收的原版归因。已有任意 Harmony prefix 或 postfix 的方法跳过，避免与显式补丁或 Mod 自身补丁重复。单个类型或方法失败只记录警告，不阻断战斗。

## 备选方案

- 为每个第三方 Mod 手工登记类型：否决。每个新 Mod、每次类型改名都要改代码，回到当前缺陷。
- 只特判 `RushdownPower`：否决。用户明确要求通用覆盖；而且其它 Mod 能力仍会落到 `UNTRACKED`。
- 补 `AbstractModel` 基类方法或 `Hook` 分发方法：否决。C# 虚分派直接进入重写方法，基类补丁不覆盖重写方法，且 `Hook` 分发处无法取得当前能力实例。
- 补 `CardPileCmd.Draw` 并检查调用栈来猜来源：否决。异步调用栈不稳定，无法可靠取得能力实例和施加来源。
- 自动补丁全部原版能力：否决。会改变已验收的原版归因，扩大回归面，且不解决第三方覆盖问题。

## 后果

- 第三方能力在战斗开始时自动接入来源上下文，包括抽牌、伤害、格挡、能量等由 hook 产生的间接效果。
- 当前环境实测自动接入 403 个第三方 hook，跳过 1 个已有前缀的方法；首次接入发生在战斗设置阶段，之后按类型缓存，不重复扫描。
- 只处理 `Task` 返回类型、非抽象、非泛型的重写方法；返回其它类型的 hook 不在本机制范围内。
- 在第一次战斗开始后才加载的第三方能力不会被已缓存的扫描覆盖；当前游戏的 Mod 加载顺序在战斗前完成，属于已知限制。
- 显式原版能力表仍是原版归因的唯一入口；第三方类型不进入原版表。
- 新机制必须与 `SP-164` 和 RQ-047 的验证一起维护。
