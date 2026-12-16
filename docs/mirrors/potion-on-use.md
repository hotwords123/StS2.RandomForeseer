# Potion OnUse mirror

## Vanilla entry

The game calls `PotionModel.OnUse(PlayerChoiceContext, Creature?)` through `PotionModel.OnUseWrapper`. The wrapper removes the potion, runs the use hooks around the effect body, and handles presentation and bookkeeping.

`PotionModel.EnqueueManualUse` supplies the owner creature when the caller omits a target and that owner is valid, while `PotionModel.IsValidTarget` defines potion-specific target semantics. In particular, potion `TargetType.Self` receives the owner creature rather than the null target used by self-targeting cards.

## Prediction entry

Combat potion previews use an explicit `OnUse` handler or one inferred from the potion effect. After target validation, the simulator removes the potion from its prediction-owned belt and runs the effect between the [potion-use hooks](../hooks/potion-use-hooks.md). Pair the returned `PredictionActionKind.PotionUse` frame with the same simulator's history. Fairy in a Bottle enters this sequence through death prevention.

## Implemented handlers

| Domain | Runtime types | Mirrored behavior |
| --- | --- | --- |
| Card generation options | `AttackPotion`, `SkillPotion`, `PowerPotion`, `ColorlessPotion` | Generates the three exact options with cloned `CombatCardGeneration`, records one options entry and then records unresolved player-choice risk. The unknown selected card and its hand insertion are not fabricated. |
| Card generation | `CosmicConcoction` | Generates the configured number of distinct colorless cards, upgrades them and adds them to the target shadow hand through generated-card history and hooks. |
| Card generation | `OrobicAcid` | Generates one Attack, Skill and Power in vanilla RNG order, makes each free this turn and adds them to the target shadow hand through generated-card history and hooks. |
| Card generation | `BottledSong` | Uses all unlocked character pools to generate one Wah, Cho and Ki card in that order with cloned `CombatCardGeneration`. Each independent selection follows the combat/run filters and full distinct shuffle, skips an empty category, and makes the result free this turn before adding the batch. This does not execute Melody or arrow effects. |
| Potion generation | `EntropicBrew` | Generates potions from the target's cloned `NonCombatGeneration` stream. Successful procurements fill open predicted slots and dispatch their hooks. Extra tooltip results show what would be available after freeing more slots before use. |
| Damage | `FirePotion`, `PotionShapedRock` | Damages the selected creature using the potion's damage amount and flags. |
| Damage | `ExplosiveAmpoule`, `FoulPotion` | The ampoule damages hittable enemies. Foul Potion's combat use damages all non-pet creatures, including players. |
| Block | `BlockPotion`, `Fortifier` | Runs Block gain hooks for the selected player. Fortifier gains twice that player's current simulated Block. The updated Block carries into the enemy-turn damage preview. |
| Block | `ShipInABottle` | Grants Block to the selected player, then applies `BlockNextTurnPower` to that player using the potion's Block value. |
| Energy | `RadiantTincture` | Grants energy to the selected player, then applies `RadiancePower` for future energy gains. |
| Death prevention | `FairyInABottle` | Restores 30% of the owner's predicted maximum HP, with a minimum heal of 1, after the death prevention hook consumes the potion. |
| Draw-pile autoplay | `DistilledChaos` | Selects cards from the top of the shadow draw pile, records each direct autoplay entry and executes each supported child card through the shared nested card-play path. |
| Draw | `BottledPotential` | Moves the shadow hand to draw, shuffles with cloned RNG and then draws the configured count. |
| Draw | `Clarity` | The selected player draws the configured number of cards, then receives `ClarityPower` for future draws. |
| Draw | `CureAll` | Applies the prediction-owned energy gain before drawing the configured count. |
| Draw | `GlowwaterPotion` | Exhausts the complete shadow hand through exhaust hooks and then draws the configured count. |
| Draw and cost randomization | `SneckoOil` | Draws first, then iterates the complete shadow hand in order and consumes cloned `CombatEnergyCosts` for each eligible non-X card. A final batch history entry snapshots all randomized hand cards for potion-draw presentation. |
| Draw | `SwiftPotion` | Draws the configured count. |
| Orb channel | `EssenceOfDarkness` | Reads the target shadow orb queue's initial capacity and channels that many Dark Orbs through the shared channel, evoke, hook and damage simulation. |
| Summon | `BoneBrew` | Summons for the selected player using the potion's Summon amount. An existing Osty gains HP or revives. |

`CardGenerationPotionMirrors.Generate` is shared by combat OnUse simulation and out-of-combat unfair previews so card pools, RNG order and card mutations have one implementation; `AddsToHand` tells the combat adapter whether to record choice options or add every result through generated-card history and hooks.

Entropic Brew previews allowed potions through the same procurement path as Alchemize. When the belt is full, Entropic Brew uses a separate RNG copy to preview what could fill slots freed before use. If procurement fails while a slot is open, the tooltip shows only the potions actually added.

## Power application inference

`InferPotionOnUseEffectsEnabled` controls inference for potions without an explicit handler. The registry caches the result by runtime type. It evaluates the current potion's dynamic vars and target during use and marks the preview with the usual inference risk.

The inferrer reads the original method body using the same IL and control-flow utilities as [card inference](card-on-play.md#general-inference). It accepts direct `PowerCmd.Apply<T>` calls that execute exactly once and discard the command result. It replays the calls in IL order against the selected creature, potion owner or hittable enemies, preserving captured amounts and enemy lists. The applier can be the potion owner, the selected target (which may be null), or an explicit null. The call uses a null card source and either boolean constant for `silent`.

Each call is matched independently. When at least one power application matches, the preview replays the supported applications and skips other effects. A potion with no matching calls receives no inferred handler.

## Unsupported and intentionally omitted behavior

Prediction omits the Joy/Sadness generation from `CrystallineEuphoria` and its resulting hooks.

The simulator tracks nested potion effects for the [post-use empty-hand check](../hooks/after-hand-emptied.md).
The game handles visual effects, waits, potion-use history and run history.
