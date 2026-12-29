# 同步预测 Runtime

Runtime 是在游戏状态副本上同步执行预测的内部后端，目前用于部分局外预测。一次预测中的操作依次修改同一份副本，后续操作可以直接读取前一步留下的模型状态和随机数进度。

## 一次预测如何保留状态

[预测上下文](../../RandomForeseerCode/Runtime/RuntimeContext.cs)在整次预测中维护对象对应关系和调用来源。场景可以按需[复制对象图](../runtime-object-graph/README.md)，在首次读写相关数据前取得副本。真实游戏状态需要从第一次复制到最后一次复制都保持稳定。

[局外上下文](../../RandomForeseerCode/Runtime/Run/RunContext.cs)从本局状态开始复制。所有玩家共用同一份跑局数据，各自保留独立的玩家状态和随机流。

场景可以把跑局之外的对象补入同一份对象图。已经复制过的对象会沿用当前预测进度。例如，[预测商店补货](../../RandomForeseerCode/OutOfCombat/Runtime/RuntimeMerchantEntryPrediction.cs)时再复制库存，库存引用的玩家与跑局中的玩家仍共用同一份副本和商店随机流。

## 局外预测历史

需要在模拟结束后统一展示的结果，按发生顺序写入当前上下文的[预测历史](../../RandomForeseerCode/Runtime/Run/RunPredictionHistoryEntry.cs)。每条记录保留当时的调用来源。若后续操作会改变需要展示的数据，记录方负责保存当时的值。

场景在同一次预测内选择要展示的记录，交给[投影层](../../RandomForeseerCode/OutOfCombat/Runtime/RunPredictionProjector.cs)生成提示。这样可以先完成所有影响后续结果的操作，再决定哪些结果需要显示以及如何分组。

## 执行边界

复制对象可以隔离字段写入，原版方法访问的全局服务仍然是真实的。预测需要逐条确认哪些操作可以直接在副本上执行，哪些要用预测实现（mirror）代替。涉及多个模型重写同一个方法时，由[同步分发](mirror-registration.md)选择实现，场景负责调用时机和顺序。

局外 Hook 统一通过局外上下文遍历监听者。原版遍历会在跑局副本上调用 Mod 注册的回调来取得额外监听者，再由兼容性设置筛选返回的模型。启用“仅调用原版 Hook 监听器”时，这些回调仍会执行。

`RunContext` 在复制本局状态和后续补入的对象时都会排除 `CombatState` 和 `PlayerCombatState`，避免沿战后房间和模组缓存的引用继续复制战斗牌及怪物行动。战后卡牌的 `CardScope` 会回退到跑局副本。

战斗房间副本仍可用于 `is CombatRoom` 判断和读取 `ExtraRewards`。读取它的 `RoomType`、`ModelId`、`Encounter`、`Act`、`Allies` 或 `Enemies` 会因战斗状态为空而抛出异常。

接入战后奖励生成或重掷时，先核对原版 Hook 对房间信息的读取。例如，`BlitzRunModel.TryModifyCardRewardOptionsLate` 在非首幕处理带有 `IsFromCombat` 标记的奖励时会读取当前房间的 `RoomType`。需要该信息时，可在复制前记录房间类型，供对应的 mirror 使用。

## 风险与回退

场景可以[只查询已注册的效果](mirror-registration.md#缺少实现时)。常规分发遇到未支持的重写时，会报告风险并使用默认行为继续预测。局外上下文记录首次风险及其来源。旧实现也可能缺少同一行为，因此正常完成的预测保留 Runtime 结果，包括空结果。

连续操作应共用同一个上下文，在释放前取得完整结果。只有复制或执行抛出异常时，才[整次回退](../../RandomForeseerCode/OutOfCombat/Runtime/RunPrediction.cs)，丢弃副本上的中间结果，从原始输入重新执行旧预测。回退期间的异常交由入口原有的错误处理逻辑处理。
