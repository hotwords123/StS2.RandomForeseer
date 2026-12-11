# Card play count hooks

Mirror files: `InCombat/Mirrors/HookMirrors.cs`,
`InCombat/Mirrors/Hooks/Card/ModifyCardPlayCountMirrors.cs`, and
`InCombat/Simulation/CombatPredictedCardExtensions.cs`.

## Hook specs

- `AbstractModel.ModifyCardPlayCount(CardModel, Creature?, int)`
- `AbstractModel.AfterModifyingCardPlayCount(CardModel)`

## Vanilla order

`CardModel.GeneratePlayCount` starts with one play plus enchantment Replay, chains every `ModifyCardPlayCount`
listener, and records only listeners that changed the count they received. It then starts a fresh listener pass and
calls `AfterModifyingCardPlayCount` only for those exact modifiers. The resulting count controls how many complete
before-play, card-effect, and after-play lifecycles execute.

The simulator mirrors these as separate value and after facades. The after facade starts the same fresh listener pass
and checks membership in the modifier list before dispatch. This path is also used when `DrumOfBattle` generates a
play count after being exhausted, matching vanilla state consumption even though that card is not entering
`OnPlayWrapper`.

## Vanilla listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `BurstPower` | 爆发 | The next configured owner Skills play one additional time. | Uses the original modifier. If selected, it consumes one stack. |
| `DuplicationPower` | 复制 | The next configured owner cards play one additional time. | Uses the original modifier. If selected, it consumes one stack. |
| `EchoFormPower` | 回响形态 | The first configured owner card series each turn play one additional time. | Implemented by combining live and shadow first-in-series started history; selected after hook is visual-only. |
| `KiVersePower` | 叽 诗句 | The next owner cards tagged Wah or Cho play once more. | Uses the original modifier. It consumes one stack when selected and carries unused stacks into later turns. |
| `OneTwoPunchPower` | 连环拳 | The next configured owner Attacks play one additional time. | Uses the original modifier. If selected, it consumes one stack. |
| `SignalBoostPower` | 信号增强 | The next configured owner Powers play one additional time. | Uses the original modifier. If selected, it consumes one stack. |
| `TagTeamPower` | 多人组队 | An Attack played by someone other than the applier gains replays if it targets the power owner or all enemies. | Adds the selected instance's predicted amount and removes that instance after modifying the play count. |
| `ThrowingAxe` | 投斧 | The owner's first card each combat plays one additional time. | Implemented with a prediction-local used-this-combat flag. |

## Parity notes

- Consuming the last stack removes the power through the simulated power command. Later play-count passes skip it.
- An unregistered mod listener may use its original value method, but if it changes the play count its unsupported
  after hook records risk instead of silently skipping a potentially prediction-relevant state commit.

## Mock model list

- None.
