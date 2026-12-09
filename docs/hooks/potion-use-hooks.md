# Potion-use hooks

In combat, `PotionModel.OnUseWrapper` removes the used potion from its owner's belt before `Hook.BeforePotionUsed`. It resolves the potion effect and dispatches `Hook.AfterPotionUsed` if the owner is still alive. An automatically triggered `FairyInABottle` follows the same sequence and restores the owner's HP before the post-use callbacks.

The simulator dispatches each phase in run hook listener order, including the combat listeners. Potion listeners and belt checks use prediction-owned slots. A fresh pass sees potions acquired or consumed by earlier effects. The combat simulation records the supported effect and hooks in the potion's action trace. The game owns execution notifications, visual effects, recorded potion-use history and the final empty-hand check.

| Hook | Listener | Predicted effect |
| --- | --- | --- |
| `BeforePotionUsed` | `SurroundedPower` / 遭到包围 | A targeted potion used by the power's owner updates the same facing state as targeted card play and enemy death. Later damage uses this facing to resolve back attacks. |
| `AfterPotionUsed` | `ReptileTrinket` / 爬行动物饰品 | The holder's potion applies `ReptileTrinketPower` through the temporary Strength lifecycle. |
| `AfterPotionUsed` | `BeltBuckle` / 腰带扣 | The relic grants Dexterity once when its owner's belt is empty after the potion's effect. |
| `AfterPotionProcured` | `BeltBuckle` / 腰带扣 | A successful procurement removes the relic's Dexterity when its owner holds a potion again. |

Potion procurement evaluates `ShouldProcurePotion` using the predicted listener sequence. It records each allowed potion for the tooltip, including when the belt is full. A potion that fits in the belt dispatches procurement hooks. When the belt fills, Entropic Brew uses a separate RNG copy for extra tooltip results. If procurement fails with an open slot, Entropic Brew ends and displays only the potions it already added.

Outside combat, Entropic Brew checks each candidate potion with the target player's `ShouldProcurePotion` listeners. The first refusal ends the preview. A target holding Sozu therefore sees no generated potions.

See [card-play hooks](card-play-hooks.md), [death hooks](death-hooks.md), and [potion effect mirrors](../mirrors/potion-on-use.md).
