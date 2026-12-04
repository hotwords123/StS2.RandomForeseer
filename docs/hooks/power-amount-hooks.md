# Power amount hooks

Coverage is based on StS2 v0.111.0. Command-level differences and limitations are maintained in
[Power command mirrors](../mirrors/power-apply.md).

## Listener coverage

| Hook | Listener / 中文名 | Original effect | Prediction status and risk |
| --- | --- | --- | --- |
| `BeforePowerAmountChanged` | Unregistered overrides | Model-specific effects before amount modifiers. | Unsupported overrides record risk. |
| `ModifyPowerAmountGivenAdditive` / `ModifyPowerAmountGivenMultiplicative` | Original listeners | Modify the amount given. | Original-method fallback; live-state dependencies remain. |
| `TryModifyPowerAmountReceived` | `ArtifactPower` / 人工制品 | Blocks a visible debuff applied to its owner. | The original value method runs while the power belongs to the predicted listener collection. |
| `TryModifyPowerAmountReceived` | Other listeners | Modify the amount received. | Original-method fallback; live-state dependencies remain. |
| `AfterModifyingPowerAmountGiven` | Unregistered overrides | Side effects of given modifiers. | Unsupported overrides record risk. |
| `AfterModifyingPowerAmountReceived` | `ArtifactPower` / 人工制品 | Decrements itself after blocking a debuff. | Runs the simulated decrement command, including nested amount hooks and removal at zero. |
| `AfterModifyingPowerAmountReceived` | Other overrides | Side effects of received modifiers. | Unsupported overrides record risk. |
| `AfterPowerAmountChanged` | `ViciousPower` / 凶恶 | Draws cards when its owner applies a positive Vulnerable change. | Supported using the shadow amount and simulated draw. |
| `AfterPowerAmountChanged` | `TemporaryStrengthPower`, `TemporaryDexterityPower`, `TemporaryFocusPower`, `TemporaryThornsPower` | Adjust the underlying power when this temporary instance gains or loses stacks. | Compares the delta with the instance's current predicted stacks. An equal delta is skipped because `BeforeApplied` already applied the initial amount. |
| `AfterPowerAmountChanged` | Other overrides | Model-specific responses to amount changes. | Unsupported overrides record risk. |

## Known limitations

The amount-change pass sees newly attached powers. A value hook that calls the original creature power
queries can still observe live membership or stacks.

`Expose` removes the existing Artifact from the predicted collection before applying Vulnerable. The subsequent
hook pass skips that Artifact. The removed instance retains its last predicted amount.
