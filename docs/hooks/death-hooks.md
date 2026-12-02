# Death hooks

Mirror files:

- `InCombat/Mirrors/HookMirrors.cs` for simulation-facing death lifecycle dispatch.
- `InCombat/Mirrors/Hooks/Death/BeforeDeathMirrors.cs` for `BeforeDeath`.
- `InCombat/Mirrors/Hooks/Death/AfterDeathMirrors.cs` for `AfterDeath`.
- `InCombat/Mirrors/Hooks/Death/ShouldDieMirrors.cs` for `ShouldDie` / `ShouldDieLate`.
- `InCombat/Mirrors/Hooks/Death/AfterPreventingDeathMirrors.cs` for `AfterPreventingDeath`.
- `InCombat/Mirrors/Hooks/Death/DeathPreventerMirrors.cs` for model behavior and shared cross-hook
  state.

## Hook specs

- `AbstractModel.BeforeDeath(Creature)`
- `AbstractModel.AfterDeath(PlayerChoiceContext, Creature, CardModel? source, bool wasRemovalPrevented, float deathAnimLength)`
- `AbstractModel.ShouldDie(Creature)`
- `AbstractModel.ShouldDieLate(Creature)`
- `AbstractModel.AfterPreventingDeath(Creature)`
- `AbstractModel.ShouldCreatureBeRemovedFromCombatAfterDeath(Creature)`
- `AbstractModel.ShouldPowerBeRemovedOnDeath(PowerModel)`
- `AbstractModel.ShouldStopCombatFromEnding()`

Death dispatch carries the nullable source card. Damage-induced kills forward the prediction-owned source through
batch kills and secondary-enemy cleanup into `AfterDeathMirrorContext.Source`; explicit non-card kills keep a null
source. Existing handled listeners do not depend on this argument.

After an unprevented death, cleanup follows `CreatureCmd.KillWithoutCheckingWinCondition`: it runs after
`AfterDeath` and any creature removal, before secondary enemies or the player's pet are killed. If the
creature dies during its own attack, cleanup runs at the end of `AttackCommand.Execute`. A monster
performing its move waits until `MonsterModel.PerformMove` finishes.

The simulator selects the owner's remaining source-backed powers using `ShouldPowerBeRemovedAfterOwnerDeath`
and `ShouldPowerBeRemovedOnDeath`. It detaches the whole batch in prediction state before invoking
`AfterRemoved` in power order with the former owner. Removed instances retain their predicted amounts. For example,
`WuppysLoyaltyPower` keeps Wuppy in combat and survives its death, while ordinary powers on the pet are removed.
For an owner still in combat, `IllusionPower` can veto removal of buffs and temporary debuffs. Once the owner
has left combat, vanilla skips this listener pass and only the power's own retention rule applies.

## BeforeDeath listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `Crusher` | 碾碎爪 | Plays boss death audio/visual setup. | Ignored. VFX/SFX only. |
| `Rocket` | 火箭 | Plays death audio/visual setup. | Ignored. VFX/SFX only. |
| `HeistPower` | 盗窃 | On thief death, returns stolen gold as an extra combat reward and updates loot history. | Ignored. Combat rewards are outside the current prediction scope. |
| `SwipePower` | 顺走 | On thief death, returns stolen deck card as an extra combat reward and updates loot history. | Ignored. Combat rewards/deck return are outside the current prediction scope. |

## AfterDeath listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `GremlinHorn` | 地精之角 | When an enemy dies, owner gains energy and draws cards. | Implemented for energy and draw. Energy is applied before draw, matching vanilla order. |
| `CompostPower` | 堆肥 | When an opposing creature dies, each living player teammate of the owner gains energy. | Implemented using shadow liveness and combat membership. Like vanilla, does not require `wasRemovalPrevented` to be false. |
| `Aeonglass` | 永世沙漏 | Music/progression side effect on own death. | Ignored. |
| `DecimillipedeSegment` | 残杀千足虫 | Segment death state/VFX handling. | Ignored in registry, but full combat-structure parity is unsupported. |
| `KinPriest` | 同族神官 | Encounter-specific death behavior. | Ignored in registry; no current prediction-relevant player turn effect. |
| `LagavulinMatriarch` | 乐加维林族母 | Stops sleep visuals / encounter death behavior. | Ignored in registry. |
| `Queen` | 女王 | Encounter-specific death/progression behavior. | Ignored in registry. |
| `SoulFysh` | 灵魂异鱼 | Encounter-specific death behavior. | Ignored in registry. |
| `TestSubject` | 实验体 #C{Count} | Encounter-specific revive/progression behavior. | Ignored in registry; precise behavior needs combat-structure support. |
| `TheInsatiable` | 无厌沙虫 | Encounter-specific death behavior. | Ignored in registry. |
| `Vantom` | 墨影幻灵 | Encounter-specific death behavior. | Ignored in registry. |
| `WaterfallGiant` | 瀑布巨兽 | Encounter-specific death behavior. | Ignored in registry. |
| `AdaptablePower` | 适者生存 | Revives/transitions Test Subject. | Deferred: requires coherent revive/transition, combat-ending and hittability state beyond source-backed membership. Retains unsupported risk. |
| `ConstrictPower` | 紧缠 | Removes this power when applier dies. | Existing-listener amount is consumed on non-prevented applier death; its side-end damage adapter reads the same state. Full collection/removal lifecycle is not simulated. |
| `DampenPower` | 抑制 | Saves and removes all upgrade levels when applied. On the last caster's death it removes itself and restores the saved levels in `AfterRemoved`. | Deferred. Restoration needs the shadow power-removal and card-upgrade lifecycle. The death listener records unsupported risk. |
| `CrabRagePower` | 蟹之怒 | When another same-side creature dies, applies Strength, gains 99 block, then removes itself. | Partial: grants the configured BlockVar through simulator GainBlock and consumes a prediction-local amount to prevent repeated grants. Strength application and power removal/listener changes remain unsupported and record incomplete risk when triggered. |
| `CoveredPower` | 掩护 | Removes covered/intercept state when applier dies. | Deferred: removal updates Intercept.coveredCreatures and may remove Intercept; consuming a single amount cannot represent this relation. Retains unsupported risk. |
| `InfestedPower` | 寄生物 | Spawns four stunned `Wriggler` creatures on owner death. | Deferred: requires creature creation, slots and new target/listener membership beyond fixed source-backed members; retains unsupported risk. |
| `GuardedPower` | 护卫 | Removes guard relation when guard dies. | Existing-listener amount is consumed on non-prevented applier death; its damage multiplier then returns neutral. No relevant model-specific removal callback exists; generic removal events remain deferred. |
| `IllusionPower` | 幻象 | Revive/stun/next move behavior. | Deferred: requires coherent revive/transition, combat-ending and hittability state. Retains unsupported risk. |
| `HexPower` | 恶咒 | Death-triggered power/card effect. | Deferred: removal clears Hexed and its global Ethereal contribution; needs coherent removal, keyword sources and card restoration. Retains unsupported risk. |
| `MagicBombPower` | 魔法炸弹 | Removes bomb if applier dies. | Existing-listener amount is consumed on non-prevented applier death; its side-end damage adapter reads the same state. Full collection/removal lifecycle is not simulated. |
| `ReattachPower` | 接续 | Revives/reattaches segment state. | Deferred: requires coherent segment revive/transition, combat-ending and hittability state. Retains unsupported risk. |
| `RavenousPower` | 饥饿 | Triggers when another ally dies and its removal proceeds. | Stuns the surviving owner and applies Strength equal to the power amount. |
| `PossessStrengthPower` | 抢夺力量 | Restores stolen Strength on owner death. | Deferred: restoring Strength needs power application/collection state shared with later value consumers. Retains unsupported risk. |
| `PossessSpeedPower` | 抢夺速度 | Restores stolen Dexterity on owner death. | Deferred: restoring Dexterity needs power application/collection state shared with later value consumers. Retains unsupported risk. |
| `ShrinkPower` | 缩小 | Removes this power when applier dies. | Existing-listener amount is consumed only on non-prevented non-player applier death; its damage multiplier shares that state. Side-end preserves negative infinite duration. Removed visuals are omitted; generic removal events remain deferred. |
| `Melancholy` | 忧郁 | On a non-prevented death, reduces this card's cost while it is in a combat pile. | Implemented for shadow hand/draw/discard/exhaust/play pile cards. |
| `SurroundedPower` | 遭到包围 | Encounter positioning/side behavior on death. | Missing; combat-structure/position support needed. |
| `SurprisePower` | 意外 | Spawns `SneakyGremlin` and `FatGremlin` creatures and transfers stolen-gold state on owner death. | Deferred: requires creature creation, slots and new target/listener membership; retains unsupported risk. |
| `StockPower` | 库存 | Spawns a replacement `Axebot` with one fewer Stock stack on owner death. | Deferred: requires replacement creature creation and target/listener membership beyond fixed source-backed members; retains unsupported risk. |
| `SteamEruptionPower` | 蒸汽喷发 | Waterfall Giant transitions to about-to-blow state. | Missing; not implementable without monster state support. |
| `ExplosivePower` | 爆炸 | Deals unpowered damage to living player creatures when its owner dies without removal prevention. | Implemented through simulator Damage over living shadow PlayerCreatures, with no dealer and SkipHurtAnim props; updates shadow player HP. |

## Death-prevention listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `FairyInABottle` | 瓶中精灵 | `ShouldDie` prevents owner death once; `AfterPreventingDeath` uses the potion wrapper, then heals owner for 30% max HP, minimum 1. | Implemented for shadow used state and healing. `BeforePotionUsed`/`AfterPotionUsed` from `OnUseWrapper` are intentionally not mirrored. |
| `LizardTail` | 蜥蜴尾巴 | `ShouldDieLate` prevents owner death once; `AfterPreventingDeath` marks the relic used and heals owner for 50% max HP, minimum 1. | Implemented for shadow used state and healing. Live relic state is not mutated. |

## Parity notes

- `CrabRagePower` preserves the original owner/side checks, including triggering when `wasRemovalPrevented` is true.
  Its block uses the normal block modifiers/hooks and shadow dead/combat-ending guards. Only its own repeated
  block grant is suppressed after consumption; the live power and listener enumeration remain unchanged.
  The preceding Strength application and the final removal lifecycle remain deferred. Regression coverage in
  `CrabRageTests` checks following-hit mitigation, trigger guards, one-time consumption, risk and live-state isolation.
- `CombatPredictionSimulator` updates shadow liveness, runs before/after death registries, records shadow creature removal for supported enemy death paths, mirrors selected player death cleanup, and records the pending-loss boundary when all shadow players are dead.
- The simulator derives combat-ending state from shadow primary-enemy liveness and `ShouldStopCombatFromEnding`; guarded hook dispatch stops at that boundary while death hooks remain unguarded. Full victory/loss teardown only occurs when a caller invokes the prediction safe-point `CheckWinCondition`.
- `ShouldStopCombatFromEnding` and `ShouldCreatureBeRemovedFromCombatAfterDeath` preserve vanilla's direct unguarded
  enumeration and short-circuit rules through `HookMirrors`; compatibility filtering removes Mod listeners only when
  explicitly enabled.
- New powers applied during prediction still lack collection membership. Full creature revival, monster move transitions, player hook deactivation and combat-loss teardown also remain partial.
- New model-specific death listeners require a separate content audit and use the registry's normal risk fallback.
- `HeistPower` and `SwipePower` are intentionally ignored because they only affect combat rewards/deck return, which is outside the current prediction scope.

## Mock model list

- `MockInvincibleOnDeathPower`
- `MockPreventDeathPower`
- `MockRevivePower`
