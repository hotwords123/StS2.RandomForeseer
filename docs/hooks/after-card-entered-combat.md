# AfterCardEnteredCombat hook

`CombatPredictionSimulator.AddToPile` dispatches `AbstractModel.AfterCardEnteredCombat(CardModel)` immediately
after inserting a card that had no previous pile into a combat pile. The listener snapshot includes the entering
card and its existing attachments. Moving between combat piles or transferring the card to another player skips
entry. If the hand is full, entry runs in the discard pile instead.

Generated cards enter one at a time. Their entry effects resolve before `AfterCardGeneratedForCombat` and the
final preview snapshot. Vanilla also dispatches this hook when `CardCmd.Transform` inserts a replacement in place.
The combat simulator currently only models entry through pile addition.

## Entry effects

The handlers in `InCombat/Mirrors/Hooks/Card/AfterCardEnteredCombatMirrors.cs` update the entering card's
prediction state. History-dependent effects combine earlier live actions with actions in the same prediction.

| Listener | Effect at entry |
| --- | --- |
| `Flatten` / 重压 | Sets this-turn cost to zero if this player's Osty has attacked this turn. The check includes gameplay clones. |
| `BansheesCry` / 女妖之嚎 | Reduces combat cost by its Energy value for each Ethereal card its owner finished playing this combat, using the keyword recorded at play completion. |
| `Midnight` / 午夜 | Reduces combat cost by the number of cards exhausted by all players this combat. |
| `Pinpoint` / 精密瞄准, `Stomp` / 踩踏 | Reduce this-turn cost for each Skill or Attack, respectively, that the owner finished playing this turn. |
| `GhostSeed` / 幽灵种子 | Grants Ethereal to the owner's basic Strike- or Defend-tagged cards that lack local Ethereal. |
| `SwordSagePower` / 剑圣 | Adds the predicted stack count to Replay on its owner's entering Sovereign Blade. |
| `GalvanicPower` / 流电, `VitalSparkPower` / 活力火花 | Apply Galvanized to a Power card or Tainted to a Skill card, respectively, using predicted stacks. Both can affect another player's cards. |
| `HexPower` / 恶咒, `RingingPower` / 昏眩 | Apply Hexed with the predicted stack count or Ringing with amount 1 to the owner's card. |
| `TangledPower` / 缠结 | Applies Entangled to the owner's Attack card. |
| `SmoggyPower` / 烟雾弥漫 | Applies Smog to the owner's Skill if the owner has started playing a Skill this turn, including a Skill currently generating the entering card. |
| `Hexed` / 邪咒 | Clears this card's affliction if its owner no longer has Hex in the prediction. |

Banshee's Cry, Midnight, Pinpoint, Stomp and Sword Sage skip gameplay clones, which already carry the original's
modifications. The six powers that apply afflictions each check the card at their turn in the listener sequence.
Once one succeeds, later powers see the occupied affliction slot.
