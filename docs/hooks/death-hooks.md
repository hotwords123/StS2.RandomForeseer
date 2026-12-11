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

When `Kill` takes a living creature to zero HP, it applies the HP loss and dispatches
`AfterCurrentHpChanged`. It then dispatches `BeforeDeath` before checking for death prevention.
The prediction history records the death-prevention decision and any HP removed by `Kill` itself
before dispatching `AfterDeath`. For example, the entry records that Fairy in a Bottle prevents
the death, and `AfterPreventingDeath` restores the player's HP. Damage previews use the decision
for lethal warnings and omit deaths caused by cleanup.

After an unprevented death, cleanup follows `CreatureCmd.KillWithoutCheckingWinCondition`: it runs after
`AfterDeath` and any creature removal, before secondary enemies or the player's pet are killed. These
subsequent deaths run their own death hooks. If a death listener restores the creature's HP, its powers
are cleaned up immediately. For an attacker that remains dead, cleanup waits for the outermost attack
or the monster's current move to finish.

The simulator selects the owner's remaining source-backed powers using `ShouldPowerBeRemovedAfterOwnerDeath`
and `ShouldPowerBeRemovedOnDeath`. It detaches the whole batch in prediction state before invoking
`AfterRemoved` in power order with the former owner. Removed instances retain their predicted amounts. For example,
`WuppysLoyaltyPower` keeps Wuppy in combat and survives its death, while ordinary powers on the pet are removed.
For an owner still in combat, `IllusionPower` can veto removal of buffs and temporary debuffs. Once the owner
has left combat, vanilla skips this listener pass and only the power's own retention rule applies.

The arrow-dependent `ShowOffPower.AfterDeath` callback shares the [attack hook coverage boundary](attack-hooks.md).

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
| `CompostPower` | 堆肥 | When any creature dies, each living player teammate of the owner gains energy. | Uses predicted liveness and combat membership. A prevented death grants no energy. |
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
| `ConstrictPower` | 紧缠 | Removes itself when its applier dies. | Removes the power on non-prevented applier death, ending its side-end damage. |
| `DampenPower` | 抑制 | Removes itself when its last caster dies. | Tracks remaining casters for an existing power and restores its saved upgrades through `AfterRemoved`. |
| `CrabRagePower` | 蟹之怒 | When another same-side creature dies, applies Strength, gains 99 block, then removes itself. | Applies the configured Strength, grants Block and removes the power in that order. |
| `CoveredPower` | 掩护 | Removes itself when its applier dies. | Removal updates Intercept's predicted covered-creature list. |
| `InfestedPower` | 寄生物 | Spawns four stunned `Wriggler` creatures on owner death. | Deferred: requires creature creation, slots and new target/listener membership beyond fixed source-backed members; retains unsupported risk. |
| `GuardedPower` | 护卫 | Removes guard relation when guard dies. | Removes the power on non-prevented applier death. |
| `IllusionPower` | 幻象 | Revive/stun/next move behavior. | Deferred: requires coherent revive/transition, combat-ending and hittability state. Retains unsupported risk. |
| `HexPower` | 恶咒 | Removes itself when its applier dies. | Removal clears Hexed from the owner's preview cards. |
| `MagicBombPower` | 魔法炸弹 | Removes the bomb when its applier dies. | Removes the power on non-prevented applier death, ending its side-end damage. |
| `ReattachPower` | 接续 | Revives/reattaches segment state. | Deferred: requires coherent segment revive/transition, combat-ending and hittability state. Retains unsupported risk. |
| `RavenousPower` | 饥饿 | Triggers when another ally dies and its removal proceeds. | Stuns the surviving owner and applies Strength equal to the power amount. |
| `PossessStrengthPower` | 抢夺力量 | Restores stolen Strength on owner death. | The death hook records risk and skips the Strength restoration. |
| `PossessSpeedPower` | 抢夺速度 | Restores stolen Dexterity on owner death. | The death hook records risk and skips the Dexterity restoration. |
| `ShrinkPower` | 缩小 | Removes itself when its non-player applier dies. | Removes the power on non-prevented death. Side-end preserves negative infinite duration. |
| `Melancholy` | 忧郁 | On a non-prevented death, reduces this card's cost while it is in a combat pile. | Implemented for shadow hand/draw/discard/exhaust/play pile cards. |
| `SurroundedPower` | 遭到包围 | After an opposing creature dies, turns toward the remaining hittable enemies if they are all on one side. | Uses simulated hittable enemies before creature removal and updates the shared facing for later attacks. |
| `SurprisePower` | 意外 | Spawns `SneakyGremlin` and `FatGremlin` creatures and transfers stolen-gold state on owner death. | Deferred: requires creature creation, slots and new target/listener membership; retains unsupported risk. |
| `StockPower` | 库存 | Spawns a replacement `Axebot` with one fewer Stock stack on owner death. | Deferred: requires replacement creature creation and target/listener membership beyond fixed source-backed members; retains unsupported risk. |
| `SteamEruptionPower` | 蒸汽喷发 | Waterfall Giant transitions to about-to-blow state. | Missing; not implementable without monster state support. |
| `ExplosivePower` | 爆炸 | Deals unpowered damage to living player creatures when its owner dies without removal prevention. | Implemented through simulator Damage over living shadow PlayerCreatures, with no dealer and SkipHurtAnim props; updates shadow player HP. |

## Death-prevention listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `FairyInABottle` | 瓶中精灵 | `ShouldDie` prevents the holder's death. `AfterPreventingDeath` uses the potion, restoring 30% max HP with a minimum of 1. | Consumes the potion from its simulated slot through the [potion-use wrapper](potion-use-hooks.md), including its pre-use and post-use callbacks. |
| `LizardTail` | 蜥蜴尾巴 | `ShouldDieLate` prevents owner death once; `AfterPreventingDeath` marks the relic used and heals owner for 50% max HP, minimum 1. | Implemented for shadow used state and healing. Live relic state is not mutated. |

## Parity notes

- `CrabRagePower` preserves the original owner/side checks, including triggering when `wasRemovalPrevented` is true.
  Its block uses the normal block modifiers/hooks and shadow dead/combat-ending guards. Removal ends its participation in later death callbacks.
  `CrabRageTests` covers Strength gain, following-hit mitigation, trigger guards, one-time consumption and live-state isolation.
- The simulator updates shadow liveness, records creature removal for supported enemy death paths, mirrors selected player death cleanup, and records pending loss when all shadow players are dead.
- The simulator derives combat-ending state from shadow primary-enemy liveness and `ShouldStopCombatFromEnding`; guarded hook dispatch stops at that boundary while death hooks remain unguarded. Full victory/loss teardown only occurs when a caller invokes the prediction safe-point `CheckWinCondition`.
- Both predicates use unguarded listener passes. Any listener can stop combat from ending through
  `ShouldStopCombatFromEnding`. Removing a dead creature requires every listener to allow
  `ShouldCreatureBeRemovedFromCombatAfterDeath`.
- Creature revival, monster move transitions, player hook deactivation and combat-loss teardown remain partial.
- New model-specific death listeners require a separate content audit.
- `HeistPower` and `SwipePower` are intentionally ignored because they only affect combat rewards/deck return, which is outside the current prediction scope.

## Mock model list

- `MockInvincibleOnDeathPower`
- `MockPreventDeathPower`
- `MockRevivePower`
