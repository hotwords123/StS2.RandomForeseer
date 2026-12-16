# Card OnPlay mirror

## Vanilla entry

The game calls each concrete `CardModel.OnPlay(PlayerChoiceContext, CardPlay)` from the card-play lifecycle. The lifecycle owns resource spending, play/result piles, wrapper hooks, enchantments, afflictions and history. The model-specific `OnPlay` body issues the card's commands.

After the card's own effect, prediction resolves the preview's [enchantment](enchantment-on-play.md) and then
its [affliction](affliction-on-play.md). If the owner dies during any of these effects, the remaining steps are skipped.

## Inference settings and card-play lifecycle

`InferCardOnPlayEffectsEnabled` is enabled by default under card resolution scope. It allows
`CardOnPlayInferrer` to inspect unregistered gameplay overrides. See the
[shared mirror registry rules](../hooks/overview.md#mirror-registry-architecture).

Subject to the usual prediction, compatibility, targeting and playability checks, a card can enter the shadow
card-play lifecycle even when its `OnPlay` body is skipped. The simulator still spends resources, moves the card
to its result pile, and runs exhaust hooks and other supported lifecycle effects. Disabling inference also preserves
that lifecycle for unregistered gameplay overrides.

With `PredictBaseGameCardsOnly` enabled, the combat-card prediction entry rejects root Mod cards before creating a
session or simulator. Nested Mod card plays still run their shadow lifecycle. The inferrer checks the runtime type
before reading IL, so an unregistered nested Mod override remains unsupported. Both settings invalidate cached
resolutions when changed so subsequent plays follow the updated policy.

## Calculated variables

`CalculatedVarMirrors` selects a multiplier by the evaluated card's runtime type and variable name.
It registers 46 formulas in v0.115.0. `FiendFire`, `KnifeTrap` and `Normality` use their calculated variables
only for display. `FlakCannon` uses the size of its pre-exhaust Status card snapshot directly in `OnPlay`.
A formula takes effect in prediction when the corresponding command is simulated.

The base and increment come from the preview, including upgrades made during prediction.
Attack commands evaluate damage on each hit. When `Thrash` reads another card's damage, that card supplies
the formula and the target is null.

| Input | Evaluation rules |
| --- | --- |
| Piles | `PreciseCut` and `Squeeze` exclude the evaluated card by its prediction identity. |
| Creatures | `DemonicShield` reads the owner's Block after HP loss and grants it to the selected ally. `Mimic` reads the ally's Block and grants it to the owner. `Unleash` uses Osty's current HP, while `Protector` and `Sacrifice` use his max HP. |
| Powers | `Mirage` sums Poison on living enemies. `Rend` checks each power's type at its predicted amount and excludes temporary powers. `Bully` and `TimesUp` use zero stacks without a target. |
| History | Live and simulated events are combined. Turn-scoped queries filter by the current side. Draws retain the original actor even after a transfer. `Anguish` and `Supermassive` count cards by creator, regardless of recipient. |
| Orbs and Melodies | `Barrage` counts orbs. `CompileDriver` and `Synchronize` count distinct orb IDs. Melody counts read the current turn's play starts and resets. |
| Run state | `TheTower` uses the current floor. `MyShinies` uses live Gold because Gold changes are outside the simulation. |

Unregistered multipliers receive the original card so callbacks can resolve its pile and combat state.
For RitsuLib computed variables, the simulator calls the original card's same-named computed variable
when available. Both fallbacks record incomplete prediction risk. They can miss simulated changes, and
cards generated during prediction have no live pile. If the callback throws, a failed multiplier leaves the
base value intact. A failed RitsuLib whole-value calculation returns zero.

## General inference

The inferrer inspects original IL through RitsuLib's `GetOriginalIl()`. Async `OnPlay` methods resolve to their generated `MoveNext` body, and the returned ordered direct call targets form a Type-level classification that the registry caches with its handler. Instance values such as upgrade state, dynamic vars and selected target are resolved only when the cached handler runs.

The general inferrer recognizes these direct templates:

| Candidate | Recognized IL shape | Mirrored behavior |
| --- | --- | --- |
| Attack | Direct `AttackCommand.Execute` call | Builds an attack from `CalculatedDamage`, `Damage` or `OstyDamage`, reads optional `HitCount`, `Repeat` or `CalculatedHits` in that priority order (otherwise energy/star X), and targets a single, all or random enemy according to the card. |
| Block | Direct `CreatureCmd.GainBlock` call | Uses `CalculatedBlock` or `Block`. Self-target cards and enemy-targeting attack cards gain block on the owner; `AnyAlly` uses the selected ally; `AllAllies` uses all living player teammates. |
| Owner draw | A supported `CardPileCmd.Draw` call-site recipe | Draws a fixed one card or the standard `Cards` value for the owner from shadow piles, including shuffle and draw hooks. |
| Fixed card generation | `CreateCard<T>(Owner)` followed by single or batch insertion, or the single-card `Shiv.CreateInHand(Owner, CombatState)` overload | Inserts cards into the owner's combat pile and runs generation hooks. Fixed cards stay out of random generation tips. |
| Owner HP loss | `CreatureCmd.Damage(choiceContext, Owner.Creature, DynamicVars.HpLoss.BaseValue, Unblockable \| Unpowered \| Move, this, cardPlay)` with an unused result | Resolves the played card's HP loss on its owner through the damage simulator. |
| Power application | A supported generic `PowerCmd.Apply<T>` call with the card owner as applier and the played card as source | Applies `T` to the owner, the selected creature or the current hittable enemies according to the target argument at that call. |
| Osty summon | `OstyCmd.Summon(choiceContext, Owner, DynamicVars.Summon.BaseValue, this)` with an unused result | Updates the owner's existing Osty using the amount on the played card's preview. |

Each recognized call contributes a step at its own IL position, including repeated calls of the same kind.
For power applications, the amount comes from an IL constant or from the exact property or string key read on the preview card's
dynamic vars. `BaseValue` preserves the decimal value and `IntValue` preserves the integer conversion.
`Friendship` and `SharedFate` negate a `BaseValue` before applying Strength; the recipe reads the preview
card's current value and applies the same sign. When a
supported local or state-machine field supplies the amount, its value is captured at the original store and reused
by its consumers. For example, `Putrefy` reads its amount once before applying Weak and Vulnerable. An unsupported
target or amount skips the application. The exact `Malaise` mirror resolves energy X once for both applications.

This covers `Comet`, `FallingStar`, `GammaBlast`, `Uppercut`, `KnowThyPlace`, `Putrefy` and `MeteorShower` without exact
registrations. Meteor Shower's two group applications retain Weak on all enemies before Vulnerable on all enemies.
Inference does not reconstruct per-target loops; Shockwave requires an exact mirror to preserve that different order.

Exceptions during inferred execution propagate to the calling prediction boundary, which logs and captures the
original failure and clears the prediction. This stops the surrounding shadow card-play lifecycle and prevents
partially simulated history, such as a draw whose result snapshot failed, from reaching projection. Original IL
inspection failures are caught before execution and leave the card without an inferred handler.

The owner-draw matcher accepts the two-argument one-card overload and the four-argument overload when the count is a
decimal constant of one, direct `DynamicVars.Cards.BaseValue`/`IntValue`, or the compiler-generated async state field
used by cards such as `Prepared`. The player slot must end in a `CardModel.Owner` getter and the four-argument
`fromHandDraw` flag must be false. `DrawWithoutBlockingOnOtherPlayers`, target-player draws, calculated counts and
nonstandard vars are rejected.

Fixed generation requires the owner to be both recipient and creator. Direct pile commands must use
a constant combat pile and insertion position. Random insertion uses the simulated Shuffle RNG.
A single card can pass directly to the command or through an immediate local store and load.

Fixed generation also recognizes loops that start at zero and increment by one while the counter is
below an integer constant or the `IntValue` or `BaseValue` of `DynamicVars.Cards` or `DynamicVars[key]`
with a literal key. The initializer must run once. The body must be straight-line after accounting for
await suspension and resumption. The simulator reads the bound once when the inferred step runs.

- For a batch, the inferrer follows the list local back to a loop containing `list.Add(CombatState.CreateCard<T>(Owner))`.
  It assumes that call supplies the batch. Other list mutations can make the count or contents inaccurate.
  `Jest` gains Block before creating `Sadness`, allowing `AllIsWellPower` to grant additional Block.
  `BrightenUp` creates two batches in order. Only the owner's batch qualifies for `SelfDeprecate`.
- For an insertion inside the loop, each iteration generates one card and resolves its hooks before
  the next generation. This covers `BladeDance` creating Shivs and `MightyShield` inserting each Dazed
  at a random position in the updated draw pile.

Draw, owner HP loss, power applications and Osty summons require the call site to execute exactly once on every normally completing path
through `OnPlay`. The check follows the first entry into an async method and treats a recognized await as
continuing at its result. A gameplay branch that bypasses the command or a loop that can repeat it excludes
that call site. For example, the successful-arrow branch of `HobblingShot` guards both debuffs across two
awaits. Both applications are skipped. A branch that rejoins before the command can still qualify.

The analysis assumes commands complete without throwing. It follows each normal loop exit and the
continuation of a `leave`; calls reachable only through exception-handler entry are omitted.
For example, `Armaments` always gains Block before its conditional upgrade loop, and `BulletTime`
always applies `NoDrawPower` after iterating the hand. Loops containing awaits still require
the state machine's suspension and resume paths to match the supported shapes.
Attack and Block retain their direct-call checks.
The draw argument matcher checks the `Owner` getter without tracing its receiver back to the played card.

The Summon matcher covers `Bodyguard`, `Afterlife` and `Reanimate`. It also preserves the Summon before Block
on `PullAggro` and before power application on `NecroMastery`.

The owner HP-loss matcher covers `BloodWall`, `Bloodletting`, `Brand`, `Breakthrough`, `DemonicShield`,
`Hemokinesis` and `Offering`. For example, Hemokinesis resolves HP loss before its attack, and Offering
resolves HP loss before its draw. Offering's energy gain is outside the inferred steps. `TheHangedMan`
uses the same damage calculation in its exact mirror.

## Osty card effects

| Card | Prediction behavior |
| --- | --- |
| `Cleanse` / 洁净 | Summons, then exhausts the only card in the owner's draw pile. An empty pile needs no choice. With multiple cards, prediction records an unresolved choice and leaves the pile intact. |
| `Dirge` / 挽歌 | Resolves energy X once and summons X times, then inserts X Souls at random positions in the draw pile. Upgraded Dirge upgrades the Souls before insertion. |
| `LegionOfBone` / 骸骨军团 | Snapshots the living players and summons for each in combat order. |
| `Sacrifice` / 牺牲 | With a living Osty, calculates Block from three times his predicted max HP, kills him, then grants the saved amount through the normal Block hooks. |
| `Spur` / 增生 | Summons, then heals the owner's existing Osty by the card's Heal value, capped at the updated max HP. |

## Exact power application mirrors

These cards need command ordering, conditions or dependent amounts beyond general inference:

| Cards / 中文名 | Exact coverage |
| --- | --- |
| `BlightStrike` / 荒疫打击 | Attacks, then applies Doom to the selected target equal to the sum of total damage from the attack results, including blocked damage. |
| `BouncingFlask` / 弹跳药瓶 | Picks a target from the current hittable enemies for each bounce using the predicted combat target RNG, then applies Poison. |
| `Brace` / 绷紧 | Grants Aim to the owner once per modified energy X, dispatching power hooks separately for each application. |
| `BubbleBubble` / 咕嘟冒泡 | Applies Poison only when the selected enemy already has Poison in the prediction. |
| `CrushUnder` / 下砸, `DyingStar` / 星灭 | Capture hittable enemies before attacking. Crush Under applies its power to the captured list in one command. Dying Star reads the amount and applies its power separately for each enemy. |
| `Dominate` / 主宰 | Apply Vulnerable, then grant Strength using the target's predicted Vulnerable stacks after application hooks resolve. |
| `EndOfDays` / 末日降临 | Applies Doom to each hittable enemy, then checks the current hittable enemies for lethal Doom. |
| `Expose` / 暴露 | Lose shadow block, remove Artifact from the target's predicted powers, then apply Vulnerable. |
| `GoForTheEyes` / 眼部攻击 | Attacks, then applies Weak if the selected enemy still intends to attack or use Death Blow after accounting for predicted stuns. |
| `Hang` / 吊杀 | Attacks using the target's predicted Hang multiplier, then adds the larger of two or the current stack count, up to a total of 999,999,999 stacks. |
| `Hibernate` / 休眠 | Applies Hibernate with the played card as the source before channeling Frost, so Frost evoked by that play already grants Block to all players. |
| `HighFive` / 击掌 | Skip the entire effect without living Osty; otherwise attack from Osty and apply Vulnerable to all enemies. |
| `KiRest` / 叽 休止符 | Applies next-turn Energy. If the owner currently holds a Wah or Cho Melody, it then applies Retain Hand. |
| `MadScience` / 疯狂科学 | Attack + Sapping variant uses its custom Weak/Vulnerable variables after attacking. All nine event variants are listed below. |
| `Malaise` / 萎靡 | Applies negative Strength and then Weak based on modified energy X, plus one for the upgraded card. |
| `Misery` / 苦难 | Snapshots the target's predicted debuffs and their appliers before attacking. Adjusts underlying debuff amounts for temporary powers, then transfers the debuffs to the other hittable enemies after the attack. Existing instances use the normal stacking rules, and new instances are cloned from the snapshot. Follow-up effects use the existing power hook coverage. |
| `MoltenFist` / 熔融之拳 | Attack, then double existing shadow Vulnerable only if the target survives and has positive stacks. |
| `Nail` / 钉住 | Attacks, then applies Weak and Vulnerable only when the selected target is currently impaled. Reads live arrow/power state without changing it. |
| `NegativePulse` / 负能量脉冲 | Gains Block before applying Doom to each hittable enemy. |
| `NoEscape` / 无处可逃 | Reads the target's predicted Doom and adds the card's extra amount for each full threshold of stacks. |
| `Outbreak` / 毒性爆发 | Applies Poison to every hittable enemy, then triggers the resulting Poison on each current hittable enemy. Immediate damage is attributed to the card and shares Poison's trigger and decrement logic with the [turn-start hook](../hooks/turn-start-hooks.md). |
| `PiercingWail` / 尖啸 | Applies temporary Strength loss separately to each hittable enemy. |
| `Resonance` / 共鸣 | Grants Strength to the owner before reducing each hittable enemy's Strength by one. |
| `Shockwave` / 震荡波 | Weak then Vulnerable for each enemy. |
| `ShowOff` / 炫技 | Grants the card's current Aim, then applies an instance of its power linked to the played preview. Predicting permanent growth from a later shot requires arrow lifecycle support. |
| `TheBomb` / 炸弹 | Applies an independent countdown and stores the played card's damage on that instance for the explosion at turn end. |
| `TheHangedMan` / 倒吊人 | Resolves the card's HP loss before applying Extra Turn with an empty card source. The extra turn prevents the local player's preview from advancing to enemy actions. |
| `Uproot` / 连根拔起 | Applies Vulnerable only when the selected target currently holds the owner's arrow. Dislodging arrows and its hooks are intentionally omitted with incomplete risk. |

A later card in the same prediction sees powers applied by earlier cards. For example, Molten Fist can double
Vulnerable first applied by Shockwave, and repeated Dominate stacks Vulnerable on the same target. Expose removes
Artifact before applying Vulnerable. Breaking block with Hand Drill still records risk because that relic's
Vulnerable application is omitted. See [power commands](power-apply.md) and [block hooks](../hooks/block-hooks.md).

## Exact draw mirrors

Draw shapes outside the owner-only rule remain exact registrations:

| Shape | Exact cards | Prediction behavior |
| --- | --- | --- |
| Ally draw | `Constellation`, `HuddleUp` | Resolves the selected player or all living player teammates from shadow state. |
| Context-derived count | `CompileDriver`, `Scrawl` | Counts distinct shadow orbs or current shadow hand capacity. |
| Conditional draw | `Fetch`, `Ftl`, `Impatience`, `Restlessness` | Evaluates the card-specific completed-play history, Osty or shadow-hand predicate before drawing. Live entries are combined with `CombatPredictionCardPlayFinishedEntry` records written at vanilla's `CardPlayFinished` point. |
| Draw-result follow-up | `EscapePlan`, `Pillage`, `Scrape` | Uses the actual shadow cards returned by draw to apply conditional block, repeated draw or discard. |
| Live arrow condition | `KiHop`, `Wrest` | Ki Hop snapshots the target's current impaled condition before attacking, then conditionally draws. Wrest draws only when the target currently holds the owner's arrow, without dislodging it; omitted dislodge effects retain risk. |
| Melody-derived count | `SteadyCadence` / 平稳韵律 | Draws according to the owner's held Melodies, then records a reset. Draw hooks resolve while the earlier Melodies are still held. |
| Discard then draw | `CalculatedGamble`, `WheelOfFortune` / 命运之轮 | Snapshots the current shadow hand before discard hooks and their nested effects. Wheel of Fortune uses its fixed draw count, including when the hand is empty. |
| Exhaust then draw | `Optimism` / 乐观 | Snapshots and exhausts each `Sadness` in the shadow hand, then makes a single draw for the original count multiplied by the card’s draw value. |

`CombatPredictionSimulator.Draw` returns the drawn `PredictedCard` objects for these follow-up mirrors and
preserves the existing history and hook order.

`Expertise` / 独门技术 and `Joy` / 喜悦 use the inferred owner-draw recipe. Expertise's RetainHandPower application
and Joy's energy gain remain unmirrored.

## Exact card generation and random selection

Generation handlers retain the shared combat card-pool filtering, detached previews, cloned RNG and generation/pile
hook order. The following cards use those existing domains:

| Cards / 中文名 | Exact coverage |
| --- | --- |
| `TheHierophant` / 教皇 | Generates distinct colorless cards with `CombatCardGeneration` and adds them to hand in one batch at their normal cost. |
| `TheLovers` / 恋人 | Generates enough cards to fill the shadow hand from the other unlocked character pools, with the original own-pool fallback and upgrade handling. |
| `TheFool` / 愚者 | Repeatedly filters cards with the `Unplayable` keyword out of the current shadow hand, shuffles the candidates with `CombatCardSelection`, and auto-plays the first card when present. |
| `TheWorld` / 世界 | Randomly returns discard cards to hand with `CombatCardSelection`, capped by the card value and current hand capacity. |
| `KiChant` / 叽 唱诵 | Performs necessary shadow shuffling, preserves the original remaining draw-pile top order, and records the top 3/4 cards as selection candidates. Stops at unresolved choice; does not fabricate the chosen card or subsequent discards. |
| `BlotOutTheSky` / 遮天蔽日 | Generates one distinct Shoot-tag card from the owner's unlocked Fool pool using `CombatCardGeneration`, makes it free this turn, then adds it through the existing generation pipeline. |
| `CaptureSpirit` / 捕捉灵魂 | Deals direct damage to the selected enemy, then inserts Souls at random positions in the draw pile. Upgrading the card increases both the damage and the number of Souls from three to four. |
| `ChoChorus` / 啾 副歌 | Gains block, snapshots Wah/Ki cards in the current shadow hand, then auto-plays them in order. Each child's mirror determines its own coverage. |
| `TheDevil` / 恶魔 | Exhausts a hand snapshot, then batch-selects that many cards from draw-pile top before auto-playing them. The upgraded version upgrades each selected card before its movement into Play. |
| `TheMagician` / 魔术师 | Calls simulator OrbAddSlots, which owns the combat-ending guard and ten-slot limit, then selects random orbs with cloned CombatOrbGeneration and channels them. Ending combat skips slot growth/channeling but does not skip the random selections. |
| `TheSun` / 太阳 | Draws and gains energy before inserting two `Soot` cards into the shadow draw pile at positions selected by `Shuffle`. |
| `TheHermit` / 隐者 | Draws after discarding the selected hand card or exhausting it if it is a Curse. An empty hand skips selection. With multiple candidates, records unresolved choice and assumes the first card of lowest rarity. Curse precedes Status and Quest, then the remaining `CardRarity` values follow enum order. The simulation proceeds to the draw. |

`TheMoon` / 月亮 and `Rummage` / 翻找 have no exact registrations. Fixed-card
generation, energy and discard/exhaust choices are not covered by a recognized owner-draw recipe. These cards retain
the general inference/unsupported boundary rather than claiming complete or choice-aware exact support.

`BeatDown`, `Catastrophe` and `Uproar` also select cards with `CombatCardSelection`. Their shuffles are local random
selection operations; actual pile shuffling continues to use `Shuffle`. Each auto-play iteration observes pile
changes and nested effects from the preceding play.

`AutoPlayFromDrawPile` moves the whole batch into Play first. It snapshots each card for the hover tip
immediately before its own auto-play attempt. The snapshot includes upgrades from The Devil and changes
from earlier cards in the batch. Rampage's own damage increase affects only subsequent plays.

## Orb cards that apply powers

| Card | Order of effects |
| --- | --- |
| `ConsumingShadow` / 吞噬暗影 | Channels all Dark orbs, then applies its power to the owner. The end-turn effect can evoke the last orb that same turn. |
| `Null` / 空值 | Attacks the target, applies Weak to it, then channels Dark. |
| `Spinner` / 旋转工艺 | The upgraded card channels Glass first. Both versions apply Spinner to the owner. Its next energy-reset trigger falls outside the preview. |

## Miscellaneous exact mirrors

The event offers three riders for each Mad Science card type.

| Type | Rider / 中文名 | Predicted effect |
| --- | --- | --- |
| Attack | Sapping / 削弱 | Covered: attack, then custom Weak and Vulnerable amounts through the shared power boundary. |
| Attack | Violence / 暴力 | Covered: attacks the selected enemy with `ViolenceHits.IntValue` hits through the shared attack pipeline, including hit-count hooks. |
| Attack | Choking / 扼杀 | Attacks, then applies `ChokingDamage` stacks of Strangle to the target. |
| Skill | Energized / 充能 | Gains Block, then gains `EnergizedEnergy.IntValue` energy. |
| Skill | Wisdom / 智慧 | Covered: block first, then `WisdomCards.IntValue` draws through shadow piles, shuffle and draw hooks. Does not use the standard `Cards` var. |
| Skill | Chaos / 混沌 | Covered: block, then generate one random character card, free this turn, into the shadow hand. |
| Power | Expertise / 专长 | Applies Strength, then Dexterity, using the variant's custom amounts. |
| Power | Curious / 好奇 | Applies Curious to the owner. Subsequent Power cards use the predicted cost reduction. |
| Power | Improvement / 精进 | Applies one stack of Improvement. Its deck upgrade triggers after combat. |

`SecondWind` snapshots every non-Attack card in the shadow hand, then exhausts and grants Block for each card in
vanilla order. Each exhaust dispatches the existing `AfterCardExhausted` mirror family, so `DarkEmbracePower` draws
from the shadow pile and the resulting cards are included in the play prediction without joining the current
Second Wind snapshot. A repeated Second Wind play takes a fresh snapshot and can therefore exhaust cards drawn by an
earlier play.

## Exact multi-hit attack mirrors

Explicit registrations can share `GeneralAttackOnPlay` even with inference disabled. They carry no inference-only
risk. The handler resolves the count once before attacking, then the attack pipeline applies hit-count hooks.

- Fixed counts include `AstralPulse`, `DaggerSpray`, `TwinStrike`, `Ricochet`, `RipAndTear` and `SwordBoomerang`.
- Calculated counts include `Barrage`, `Finisher`, `Flechettes`, `HelixDrill`, `LunarBlast`, `PullFromBelow`,
  `Radiate`, `Rattle`, `RhythmStrike` and `TearAsunder`.
- `GoldAxe` and `WahSymphony` use the same handler with damage recalculated on each hit.

Multi-hit attacks whose count or follow-up effects cannot be reconstructed by the general attack template use the
central `MultiHitAttackCardMirrors` registration group:

| Shape | Exact cards | Prediction behavior |
| --- | --- | --- |
| Conditional count | `Dismantle`, `HeavenlyDrill`, `Spite` | Reconstructs target Vulnerable, the doubled energy-X threshold, and the current-turn HP-loss condition. |
| Multi-step lifecycle | `FiendFire`, `GunkUp`, `Maul`, `SovereignBlade` | Exhausts a snapshot of the shadow hand before attacking, generates the fixed `Slimed`, grows all shadow `Maul` copies, or resolves Seeking Edge targeting and Parry block. |

`Dismantle`, `GunkUp`, `Maul`, `SovereignBlade` and `Spite` read `DynamicVars.HitCount` in their dedicated logic;
the selection handlers for `Thrash` and `Uproar`, and the orb handler for `Refract`, do the same. Refract's separate
orb-channel count still uses `Repeat`.

Helix Drill subtracts the current unfinished play's actual `Resources.EnergySpent` from the combined energy history.
It does not subtract the energy value used for X or free-play resolution. Fiend Fire still snapshots and exhausts
the actual shadow hand before attacking; its new calculated hit-count var does not replace that command sequence.

These handlers read the required hit-count inputs directly. Dismantle checks the target's predicted Vulnerable
before attacking. Sovereign Blade reads its owner's predicted Parry stacks after the attack to resolve block.

Beat Down retains its own per-selected-card ending check before resolving each random target. Relying only on the
shared auto-play command would incorrectly consume an extra `CombatTargets` RNG value after an earlier selected card
ends combat. If the settings omit a random target, the selected card moves to its result pile without being
played, and the mirror continues with the next card.

## Special exact handlers

| Card | Prediction behavior |
| --- | --- |
| `ChoLimbs` / 啾 四肢 | Gains Block twice. The separate [energy cost mirror](../hooks/card-play-hooks.md#trymodifyenergycostincombat-listeners) handles the Wah or Ki Melody discount. |
| `ChoFirm` / 啾 坚定 | Gains Block once, plus a second gain if the owner has an available Arrow in the live combat state. |
| `Synchronize` / 同步 | Applies temporary Focus using the current orb types and the preview's upgrade value. |
| `HarmonicShield` / 和声之盾 | Gains Block once plus once per held Melody. Each gain runs the Block hooks. |
| `Intercept` / 拦截 | The owner gains Block, then applies [Covered](power-apply.md#covered-and-intercept) to the selected ally. |
| `Mimic` / 拟态 | Uses the selected ally's current predicted Block to calculate the owner's Block gain. The ally keeps their Block. |
| `RhythmStrike` / 节奏打击 | Attacks once plus once per held Melody. The simulator applies hit-count hooks to the resulting attack. |
| `SculptingStrike` / 雕琢打击 | After the attack, gives Ethereal to every eligible shadow hand card when all fit the selection count. An upgraded card selects up to two. More candidates leave an unresolved player choice. |
| `EvilEye` / 邪眼 | Gains Block once, plus a second gain if the owner exhausted a card this turn. Reads live history and exhausts recorded by the simulation. |
| `DeathsDoor` / 死亡之门 | Gains Block once, plus `Repeat` separate gains if the owner applied Doom this turn. Reads live and predicted power receipt history, matching the applier rather than the recipient. |
| `MementoMori` / 铭记死亡 | Attacks the hittable enemy with the lowest predicted current HP, keeping combat order on ties. Target selection consumes no RNG. |
| `PactsEnd` / 契约终结 | Attacks all opponents when the owner's predicted Exhaust Pile meets the card's threshold. |
| `BoneShards` / 碎骨 | If Osty is alive in the prediction, Osty attacks all opponents, the owner gains Block, and the simulator kills Osty if he is still alive. |

Each repeated Block gain dispatches the Block hooks separately in effect order.

`Timber` / 大树将倾 groups its selected-target hit and its conditional follow-up in the same `SimAttackContext`.
The follow-up hits all currently hittable opponents when the first hit reports a kill, sharing one pair of
attack hooks with the first hit. `WahBlast` / 哇 爆破 attacks all opponents once or twice according to whether
the owner currently holds a Cho or Ki Melody. `WahSymphony` / 哇 交响乐 counts Cho or Ki cards in
the owner's shadow combat piles for its damage multiplier. `WahHammer` / 哇 战锤 shares the
general attack handler but has an exact damage multiplier adapter that matches original/preview source identity
and reads the target's predicted ImpaledPower membership.

Arrow conditions such as Nail's impalement check read live arrow state. Shooting, dislodging, returning arrows
and their associated hook effects remain outside these handlers, so a chain that moves an arrow can diverge.

`Claw` attacks before increasing the damage of all the owner's Claws in the shadow piles, including the copy in play.
`Rampage`, `TheBall` and `TheScythe` increase the damage of the played preview only.
A replay therefore uses the damage gained from the preceding play. The Scythe's permanent deck copy stays untouched.
`GoldAxe` counts completed card plays from both the live combat history and the current prediction.
`Whistle` attacks first, then stuns the target so its next move contributes no attack damage.

`EchoingSlash` and `Omnislice` are explicitly registered because their `OnPlay` bodies group multiple damage calls
inside vanilla `AttackContext`, which the general attack inference cannot represent. Their handlers use
`SimAttackContext` to dispatch the shared attack hooks and mirror each card's conditional or chained hit logic.

Omnislice's spread uses `ValueProp.Move` with only the cap damage hooks. It carries the first hit's resolved damage
without applying ordinary additive or multiplicative modifiers again, while retaining powered damage and Thorns
semantics. The spread excludes the original selected target, matching vanilla even when the first hit is redirected.

## Deliberate limits and risks

- Only calls directly present in the original `OnPlay`/`MoveNext` body are considered. Same-card helpers, virtual/interface dispatch, delegates, reflection and arbitrary transitive calls are not followed.
- Original IL does not include behavior introduced by Harmony prefixes, postfixes or transpilers.
- Direct attack and block calls may still be conditional. Their inferred actions can run in a state where vanilla would skip them. Draw and power applications use the exactly-once check described above.
- General attack, block and owner-draw parameter resolution is intentionally limited to standard dynamic-var, count and target templates. Calculated special values, dependent command results and nonstandard targeting require exact mirrors.
- Direct `Cards.IntValue` recipes reuse `Cards.BaseValue` when the cached action executes. Vanilla card-count vars are integral, but a Mod card with a fractional value could differ because the simulator applies draw-count ceiling instead of first truncating to `IntValue`.
- `WahChoKi` / 哇 啾 叽 uses the inferred attack, block and draw actions in order.
- Fixed generation skips hand-space calculations, clones and transformations. These require separate handling to preserve timing and card state.
- Power application dispatches amount modifiers and lifecycle hooks. Unregistered gameplay callbacks record prediction risk.
- Melody queries combine this turn's live and predicted play starts and melody resets for the player. A reset clears all held tags. A hook associated with a particular play uses the history through its start, so nested plays cannot change whether that play gained a Melody.
- The transformations used by `Florescence` / 怒放, `Growth` / 生长, `MourningBlow` / 悲痛一击 and `PunchOfJoy` /
  喜悦之拳 need shadow card replacement and listener updates before their resulting hand can be predicted.
- A recognized attack or block whose runtime card lacks a supported damage/block var or target shape skips that general action and records incomplete risk; its Type-level classification remains cached.

These limits are intentional. Expanding inference should add narrowly named, offline-verifiable templates rather than evolve into a general IL interpreter.

## Maintenance

If the inferrer starts reading another external setting, invalidate its cached resolutions when that setting changes.

When adding an inferred template, match an unambiguous original command and define conservative parameter and target
resolution. Preserve call order where RitsuLib exposes it, add positive and negative offline samples, and document
omitted control flow. New templates must continue to clone RNG and mutate only prediction-owned state.
