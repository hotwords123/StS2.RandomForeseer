# Power amount hooks

Coverage is based on StS2 v0.111.0. Command-level differences and limitations are maintained in
[Power command mirrors](../mirrors/power-apply.md).

## Listener coverage

| Hook | Listener / 中文名 | Original effect | Prediction status and risk |
| --- | --- | --- | --- |
| `BeforePowerAmountChanged` / `ModifyPowerAmountGivenMultiplicative` | `UnsettlingLamp` / 不安油灯 | The first card that applies a visible debuff to an enemy without Artifact doubles its debuffs until the card finishes. | A live triggering card or finished flag initializes the relic as spent. The multiplier and the [after-play hook](card-play-hooks.md) share the trigger chosen within this prediction using predicted Artifact membership. When the first debuff is a temporary power, the underlying stat change receives the already-doubled amount once. |
| `BeforePowerAmountChanged` | Unregistered overrides | Model-specific effects before amount modifiers. | Unsupported overrides record risk. |
| `ModifyPowerAmountGivenAdditive` / `ModifyPowerAmountGivenMultiplicative` | Original listeners | Modify the amount given. | Original-method fallback; live-state dependencies remain. |
| `TryModifyPowerAmountReceived` | `ArtifactPower` / 人工制品 | Blocks a visible debuff applied to its owner. | The original value method runs while the power belongs to the predicted listener collection. |
| `TryModifyPowerAmountReceived` / `AfterModifyingPowerAmountReceived` | `RuinedHelmet` / 损毁头盔 | Doubles its owner's first positive Strength gain each combat. | Uses the relic's current availability and consumes it in the prediction after it modifies a gain. |
| `TryModifyPowerAmountReceived` | Other listeners | Modify the amount received. | Original-method fallback; live-state dependencies remain. |
| `AfterModifyingPowerAmountGiven` | Unregistered overrides | Side effects of given modifiers. | Unsupported overrides record risk. |
| `AfterModifyingPowerAmountReceived` | `ArtifactPower` / 人工制品 | Decrements itself after blocking a debuff. | Runs the simulated decrement command, including nested amount hooks and removal at zero. |
| `AfterModifyingPowerAmountReceived` | Other overrides | Side effects of received modifiers. | Unsupported overrides record risk. |
| `AfterPowerAmountChanged` | `ShroudPower` / 厄运之衣 | Grants Block when its owner is the applier of a Doom change. | Grants unpowered Block equal to the owner's predicted Shroud stacks. |
| `AfterPowerAmountChanged` | `SleightOfFleshPower` / 血肉戏法 | Damages an enemy when the owner causes a nonzero power change classified as a debuff by `GetTypeForAmount(delta)`. | Deals unpowered damage equal to the owner's predicted Sleight of Flesh stacks. Changes to `ITemporaryPower` instances are skipped. |
| `AfterPowerAmountChanged` | `SwordSagePower` / 剑圣 | Adjusts Replay on the owner's `SovereignBlade` / 君王之剑 cards by the change in stacks. | Adds the signed integer delta to the mutable preview of each matching card in the owner's simulated combat piles. |
| `AfterPowerAmountChanged` | `ViciousPower` / 凶恶 | Draws cards when its owner applies a positive Vulnerable change. | Supported using the shadow amount and simulated draw. |
| `AfterPowerAmountChanged` | `VitalSparkPower` / 活力火花 | Updates existing Tainted afflictions on all players' combat cards when its own stacks change. | Ignored. Stacks gained during enemy actions affect damage on the next enemy turn, beyond the current preview. |
| `AfterPowerAmountChanged` | `TemporaryStrengthPower`, `TemporaryDexterityPower`, `TemporaryFocusPower`, `TemporaryThornsPower` | Adjust the underlying power when this temporary instance gains or loses stacks. | Compares the delta with the instance's current predicted stacks. An equal delta is skipped because `BeforeApplied` already applied the initial amount. |
| `AfterPowerAmountChanged` | Other overrides | Model-specific responses to amount changes. | Unsupported overrides record risk. |

## Known limitations

The amount-change pass sees newly attached powers. A value hook that calls the original creature power
queries can still observe live membership or stacks.

When a `SovereignBlade` enters combat with Sword Sage already active, the immediate Replay bonus depends on
[`AfterCardEnteredCombat`](after-card-entered-combat.md), which the simulator currently skips.

`Expose` removes the existing Artifact from the predicted collection before applying Vulnerable. The subsequent
hook pass skips that Artifact. The removed instance retains its last predicted amount.
