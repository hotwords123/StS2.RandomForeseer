# CardModel.IsPlayable mirror

Mirror files: `InCombat/Mirrors/Cards/CardIsPlayableMirrors.cs` and
`InCombat/Simulation/CombatPredictionSimulator.Card.cs`.

Fair-mode card prediction evaluates `CardModel.IsPlayable` after prediction-aware keyword, resource, and
`Hook.ShouldPlay` checks. For a card that uses its original getter, reads of live piles, creatures or combat history
can disagree with the predicted state. The overrides below use shadow state for those checks.

## Vanilla card coverage

| Model | 中文名 | Original condition | Current mirror status |
| --- | --- | --- | --- |
| `Clash` | 交锋 | Every card in the owner's hand is an Attack. | Implemented from the shadow hand and predicted card types. |
| `GrandFinale` | 华丽收场 | The owner's draw pile is empty. | Implemented from the shadow draw pile. |
| `HighFive` | 击掌 | The owner's Osty is present and alive. | Implemented from the live Osty identity and shadow creature liveness. |

## Parity notes

- An empty hand satisfies `Clash`, matching vanilla `Enumerable.All` behavior.
- `HighFive` returns false when the owner has no Osty or shadow damage has killed Osty.
