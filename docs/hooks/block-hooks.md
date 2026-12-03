# Block hooks

Simulation-facing hook facade: `InCombat/Mirrors/HookMirrors.cs`.

Mirror files:

- `InCombat/Mirrors/Hooks/Block/BeforeBlockGainedMirrors.cs`
- `InCombat/Mirrors/Hooks/Block/AfterBlockGainedMirrors.cs`
- `InCombat/Mirrors/Hooks/Block/AfterBlockBrokenMirrors.cs`
- `InCombat/Mirrors/Hooks/Block/ShouldClearBlockMirrors.cs`
- `InCombat/Mirrors/Hooks/Block/ModifyBlockMirrors.cs`
- `InCombat/Mirrors/Hooks/Block/AfterModifyingBlockAmountMirrors.cs`
- `InCombat/Simulation/CombatPredictionSimulator.Block.cs`
- `InCombat/Simulation/CombatPredictionSimulator.Damage.cs`

## Hook specs

- `AbstractModel.ShouldClearBlock(Creature)` checks combat listeners in order and returns the first preventer.
  BarricadePower, BlurPower and BurrowedPower preserve their owner's block while active in prediction state.
  SturdyClamp prevents clearing its owner's block; its cap is applied separately by `AfterPreventingBlockClear`.

- `AbstractModel.BeforeBlockGained(Creature, decimal, ValueProp, CardModel?)`
- `AbstractModel.ModifyBlockAdditive(Creature, decimal, ValueProp, CardModel?, CardPlay?)`
- `AbstractModel.ModifyBlockMultiplicative(Creature, decimal, ValueProp, CardModel?, CardPlay?)`
- `AbstractModel.AfterModifyingBlockAmount(decimal, CardModel?, CardPlay?)`
- `AbstractModel.AfterBlockGained(Creature, decimal, ValueProp, CardModel?)`
- `AbstractModel.AfterBlockBroken(PlayerChoiceContext, Creature target, Creature? breaker)`

## BeforeBlockGained listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| None | - | No vanilla listener currently overrides this hook. | Empty registry is correct. |

## ModifyBlockAdditive listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `DexterityPower` | 敏捷 | Modifies powered card or monster move Block by the owner's Dexterity. | Reads the card owner's predicted Dexterity, or the target's Dexterity when there is no source card. |
| `FastenPower` | 勒紧 | Adds its amount to the owner's powered card or monster move block when the source is absent or has the Defend tag. | Uses the predicted amount and checks the source preview's tags. |
| `StretchPower` | 拉伸 | Adds the starting Stretch amount to qualifying block throughout the selected owner CardPlay, including block from Adroit, then consumes that starting amount after the play. | Exact adapter checks powered block and ownership and shares the selected occurrence and starting amount with before/after card hooks. Null-play previews read the remaining amount when `GainsBlock` accepts the preview card or its enchantment. Nested different plays receive no bonus. The original live gaveBonusBlock write is isolated. |

## ModifyBlockMultiplicative listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `PaelsLegion` | 佩尔的士兵 | Doubles block while its cooldown allows, then commits the selected card occurrence. | Exact adapter shares shadow cooldown and the exact CardPlay with AfterModifyingBlockAmount/AfterCardPlayed; nested plays cannot borrow pending doubling. |
| `ShadowmeldPower` | 融入暗影 | Doubles each block gain of its owner once per stack. | Uses the predicted amount as the exponent of 2. |
| `Vambrace` | 臂甲 | Doubles block once per combat for the selected owner card. | Exact adapter shares shadow triggering-card identity and once-per-combat state with selected-modifier and after-play commits. |
| `UnmovablePower` | 不动 | Doubles qualifying block up to the configured number of card-play occurrences this turn. | Counts distinct `CardPlay` instances across current-turn live and predicted block gains. Repeated gains in a single play share one count, and gains from the current play do not spend its own eligibility. |

## AfterBlockGained listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `BeaconOfHopePower` | 希望灯塔 | During owner's turn, after owner gains block, gives living player teammates half as much block once per trigger chain. | Implemented with reentry guard. Matches original relevant state change. |
| `JuggernautPower` | 势不可当 | After owner gains positive block, rolls a random hittable enemy and deals damage. | Implemented with cloned `CombatTargets` and simulator `Damage`. |

## AfterBlockBroken listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `BurrowedPower` | 埋地 | When the Tunneler's block breaks, stun it and remove Burrowed. | The living Tunneler's next move has no attack. Removing Burrowed clears its remaining block. |
| `HandDrill` | 手钻 | When owner or owner's pet breaks an enemy's block, applies Vulnerable to that enemy. | Applies the configured Vulnerable through the predicted power command. |

## Parity notes

- Successful positive modified block gains are recorded after the shadow block write and before `AfterBlockGained`,
  matching vanilla history timing. These semantic records leave live history unchanged and add no new presentation.

- StS2 v0.109.0 added `PlayerChoiceContext` and the nullable block-breaking creature to
  `AfterBlockBroken`. The simulator forwards the damage dealer as `breaker`.
- Explicit block loss also dispatches `AfterBlockBroken` when positive shadow block reaches zero, forwarding the
  remover. `Expose` uses this command; its Hand Drill interaction still records risk under the listener coverage above.
- Vanilla `Hook.AfterBlockBroken` deliberately iterates `combatState.IterateHookListeners()`
  directly instead of using the normal combat-ending guard, so a block-breaking killing hit still
  dispatches the hook. The mirror uses the same unguarded listener path and runs before
  `AfterCurrentHpChanged` and post-damage hooks.
- `CombatPredictionSimulator.GainBlock` follows v0.109.0 by returning before block hooks when the
  target is already dead in shadow state.
- Card-sourced block gains forward the simulated source and `CardPlay` to the prediction-aware block modifier path,
  matching vanilla modifiers that inspect the current card play.
- The prediction-aware block hook mirrors preserve vanilla enchantment/additive/multiplicative order. Unregistered
  value listeners call their original read-only methods; exact registrations replace prediction-state-dependent
  live-state reads without unsupported-risk noise. Their selected-modifier commit shares the exact `CardPlay` with
  `AfterCardPlayed`, so cooldown and once-per-combat consumption remain occurrence-safe in nested chains.
  `PaelsLegion` doubles only while no play has been selected or the current CardPlay is the selected occurrence;
  nested plays do not borrow the pending outer play's doubling.
- `AfterModifyingBlockAmount` is a side-effect hook and therefore uses the full action registry for listeners selected
  by the value passes. The `FastenPower` callback is ignored because it only flashes;
  `PaelsLegion` and `Vambrace` commit shadow state. An unregistered override is not executed against the live model and
  records `MethodNotMirrored`, because a Mod listener may change prediction-relevant state.

## Mock model list

- None.
