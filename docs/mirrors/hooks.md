# Hook 的预测态与原版回退

[战斗内](../../RandomForeseerCode/InCombat/Mirrors/HookMirrors.cs)和[战斗外](../../RandomForeseerCode/OutOfCombat/Mirrors/HookMirrors.cs)的 `HookMirrors` 负责整个 hook 的调用上下文、枚举和分阶段处理。注册表只处理单个监听者。接入时先确定哪些模型应该参与，再判断能否安全调用它们的原版实现。

## 监听者从哪里来

直接转发整个 hook 会使用游戏自己的枚举器。预测中新增或移除了能力、移动了卡牌时，原版枚举可能漏掉新监听者或调用已经失效的模型。此时用[预测态枚举](../../RandomForeseerCode/InCombat/Simulation/CombatPredictionState.Listeners.cs)，保留原版的枚举时点、阶段和短路条件。

例如卡牌按预测牌堆入选，用来源牌识别身份，附魔和侵蚀则取自收集时的预览。若分发期间才复制卡牌并清除侵蚀，旧快照可能仍持有真实侵蚀对象。模拟器要单独追踪它的移除状态，避免修改真实牌或再次调用旧对象。

预测态枚举通过 `ModHelper` 取得对局和战斗订阅者。直接修改原版枚举器的扩展（如 RitsuLib 的 capability 监听者）需要另行接入。

启用兼容性过滤时，`HookMirrors` 默认通过 `CompatibilityUtils.FilterHookListeners` 只保留原版监听者。`ModifyDamage` 是一个例外。原版卡面预览会反复计算伤害，明显的副作用通常会在试玩时暴露，因此预测仍调用 Mod 的伤害修正。

## 未注册的监听者如何处理

有副作用的回调通常走[完整分发](overview.md)，由注册表处理不支持的实现。只需替换少数只读方法时，使用 `TryInvokeRegistered`。未命中时由调用方决定后续行为，该方法本身不推断也不记录风险。

例如 `ModifyAttackHitCount` 未命中时在同一轮调用原版方法，保留其他监听者对命中次数的修正。若要有意跳过某类未注册回调，应在分发处说明可能遗漏的影响。即使数值修正能安全转发，消耗层数或次数的后续回调也要独立判断，否则下一次动作可能重复获得加成。
