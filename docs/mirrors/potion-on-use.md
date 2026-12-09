# Potion OnUse mirror

## Vanilla entry

StS2 v0.109.0 executes `PotionModel.OnUse(PlayerChoiceContext, Creature?)` inside `PotionModel.OnUseWrapper` after removing the potion and dispatching `Hook.BeforePotionUsed`. The wrapper also owns VFX, waits, combat effect bookkeeping, potion-use history, `Hook.AfterPotionUsed`, run history and the empty-hand check; those wrapper responsibilities are separate from the model-specific `OnUse` body.

`PotionModel.EnqueueManualUse` supplies the owner creature when the caller omits a target and that owner is valid, while `PotionModel.IsValidTarget` defines potion-specific target semantics. In particular, potion `TargetType.Self` receives the owner creature rather than the null target used by self-targeting cards.

## Prediction entry

Combat potion previews require an explicit `OnUse` handler. After target validation, the preview covers the
potion's effect body. Pair the returned `PredictionActionKind.PotionUse` frame with the same simulator's history.

## Implemented handlers

| Domain | Runtime types | Mirrored behavior |
| --- | --- | --- |
| Card generation options | `AttackPotion`, `SkillPotion`, `PowerPotion`, `ColorlessPotion` | Generates the three exact options with cloned `CombatCardGeneration`, records one options entry and then records unresolved player-choice risk. The unknown selected card and its hand insertion are not fabricated. |
| Card generation | `CosmicConcoction` | Generates the configured number of distinct colorless cards, upgrades them and adds them to the target shadow hand through generated-card history and hooks. |
| Card generation | `OrobicAcid` | Generates one Attack, Skill and Power in vanilla RNG order, makes each free this turn and adds them to the target shadow hand through generated-card history and hooks. |
| Card generation | `BottledSong` | Uses all unlocked character pools to generate one Wah, Cho and Ki card in that order with cloned `CombatCardGeneration`. Each independent selection follows the combat/run filters and full distinct shuffle, skips an empty category, and makes the result free this turn before adding the batch. This does not execute Melody or arrow effects. |
| Potion generation | `EntropicBrew` | Uses `Rng.ForPlayer(target).NonCombatGeneration` and the shared reward helper. The simulator retains the cloned stream across repeated calls. The mirror creates a mutable instance for each result and calls `ProcurePotion` to assign the owner and record the preview. It previews enough results to fill the target's entire potion belt so players can account for discards before use. |
| Damage | `FirePotion`, `PotionShapedRock` | Damages the selected creature using the potion's damage amount and flags. |
| Damage | `ExplosiveAmpoule`, `FoulPotion` | The ampoule damages hittable enemies. Foul Potion's combat use damages all non-pet creatures, including players. |
| Block | `BlockPotion`, `Fortifier` | Runs Block gain hooks for the selected player. Fortifier gains twice that player's current simulated Block. The updated Block carries into the enemy-turn damage preview. |
| Draw-pile autoplay | `DistilledChaos` | Selects cards from the top of the shadow draw pile, records each direct autoplay entry and executes each supported child card through the shared nested card-play path. |
| Draw | `BottledPotential` | Moves the shadow hand to draw, shuffles with cloned RNG and then draws the configured count. |
| Draw | `Clarity` | Draws the configured count. Its later power application cannot affect the displayed draw result and remains outside the unsupported power state domain. |
| Draw | `CureAll` | Applies the prediction-owned energy gain before drawing the configured count. |
| Draw | `GlowwaterPotion` | Exhausts the complete shadow hand through exhaust hooks and then draws the configured count. |
| Draw and cost randomization | `SneckoOil` | Draws first, then iterates the complete shadow hand in order and consumes cloned `CombatEnergyCosts` for each eligible non-X card. A final batch history entry snapshots all randomized hand cards for potion-draw presentation. |
| Draw | `SwiftPotion` | Draws the configured count. |
| Orb channel | `EssenceOfDarkness` | Reads the target shadow orb queue's initial capacity and channels that many Dark Orbs through the shared channel, evoke, hook and damage simulation. |

`CardGenerationPotionMirrors.Generate` is shared by combat OnUse simulation and out-of-combat unfair previews so card pools, RNG order and card mutations have one implementation; `AddsToHand` tells the combat adapter whether to record choice options or add every result through generated-card history and hooks.

`EntropicBrewMirrors.Generate` similarly shares the full-belt potion reward policy between combat history and out-of-combat HoverTips without fabricating combat state or mutating potion slots.

## Unsupported and intentionally omitted behavior

Prediction omits the Joy/Sadness generation from `CrystallineEuphoria` and its resulting hooks.

The prediction excludes the `OnUseWrapper` lifecycle, including `Hook.BeforePotionUsed`, `Hook.AfterPotionUsed`,
potion removal, combat effect bookkeeping, potion-use and run history, and the empty-hand check. Potion-slot
mutation, VFX, waits and UI cost animations are also outside this entry.
