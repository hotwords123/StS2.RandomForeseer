# 卡牌和药水的效果推断

开启推断后，注册表会将没有显式注册且影响玩法的 `OnPlay` 或 `OnUse` 覆写交给推断器。
推断器从原始 IL（方法编译后的中间语言指令）中逐个识别命令。匹配到至少一步就能生成处理方法，
执行时只模拟已识别的部分，注册表会在执行前记录预测不完整的风险。

## 何时写显式 mirror

先确认命令的执行条件、顺序、参数读取时机和目标能否从调用点确定。如果后续效果依赖前一步的结果，
或多次伤害需要共享一次攻击的前后钩子，显式写出整个过程。例如 `OmnisliceOnPlay` 在同一个
`SimAttackContext` 中使用首击结算结果计算后续伤害。显式注册会取代推断，需要覆盖其余相关效果，
其中符合通用规则的部分可以直接复用 [GeneralCardMirrors](../../RandomForeseerCode/InCombat/Mirrors/Cards/OnPlay/GeneralCardMirrors.cs)。

同样的判断也适用于分批生成卡牌。例如 `CrystallineEuphoria` 先生成一批牌，等入堆和相关回调完成，
再按目标玩家剩余的手牌空间决定第二批的数量。这种依赖中间状态的行为需要显式实现，当前药水推断无法覆盖。

排查缺失的预览时，先区分预测入口和效果本身。卡牌通过入口检查后，即使跳过 `OnPlay`，
模拟器仍可处理支付资源、移动卡牌和触发钩子。开启 `PredictBaseGameCardsOnly` 会在入口排除
Mod 卡牌，连锁打出的 Mod 卡牌仍可进入出牌流程，卡牌推断器会在读取 IL 前检查这一设置。
手动使用药水的预测入口则要求 `OnUse` 有显式或推断出的处理方法。

## 如何扩展推断

从 [CardOnPlayInferrer](../../RandomForeseerCode/InCombat/Mirrors/Cards/OnPlay/Inference/CardOnPlayInferrer.cs) 或
[PotionOnUseInferrer](../../RandomForeseerCode/InCombat/Mirrors/Potions/OnUse/PotionOnUseInferrer.cs) 进入。两者通过 RitsuLib 的 `GetOriginalIl()`
读取方法体，异步方法读取 `MoveNext`。匹配范围限于方法体里的直接调用，辅助方法内部的命令和
Harmony 补丁引入的行为都可能遗漏。药水目前只推断施加能力的命令。

- **检查执行次数。** 若模板要求命令恰好执行一次，用 [EffectControlFlow](../../RandomForeseerCode/InCombat/Mirrors/Inference/EffectControlFlow.cs) 的 `ExecutesOnce` 检查每条正常完成的路径，
  包括跨 `await` 的分支。固定卡牌生成另可识别简单计数循环。攻击和格挡目前只检查直接调用，
  因此可能执行原版会跳过的步骤，扩展其他命令时应单独验证控制流。
- **保留读取时机。** 按 IL 顺序执行各步。若原版先把数值或目标列表存入局部变量，多个命令随后复用，
  应在原来的存储位置捕获一次。逐次重读可能把前一个命令的钩子产生的变化带入后续命令。
- **限定匹配范围。** 检查重载、参数来源和返回值用途。用一个应命中的例子和一个只差关键条件的反例
  核对匹配边界。遇到无法解释的参数或分支时跳过该调用点。已经开始模拟后若发生异常，应交给预测入口
  处理，避免把执行到一半的历史投影给玩家。

## 缓存的有效期

`MethodMirrorRegistry` 按实际运行时类型缓存解析结果，包括无法推断的结果。缓存的处理方法只能保留
命令结构，升级状态、动态变量、目标和捕获值都要在每次执行时重新取得。切换 `AllowInference`
会自动清除对应缓存。如果新增设置会影响哪些类型或调用点能被识别，需在设置变更时让相应缓存失效，
可参考 [PredictionSettingsController](../../RandomForeseerCode/Settings/PredictionSettingsController.cs) 对 `PredictBaseGameCardsOnly` 的处理。
