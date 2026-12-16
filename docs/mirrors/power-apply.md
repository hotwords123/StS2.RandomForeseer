# Power command mirrors

`CombatPredictionSimulator.ApplyPower`, `ModifyPowerAmount`, `DecrementPower` and `RemovePower` mirror the prediction-relevant parts of `PowerCmd`.
Power amounts use shared prediction state; the full power domain is not yet simulated.
Hook coverage is documented in [Power amount hooks](../hooks/power-amount-hooks.md).

## Differences and known limitations

- **New powers:** after `BeforeApplied`, a nonzero application to an eligible target appends the prediction-owned
  instance to its owner's powers. Selected modifier callbacks and `AfterApplied` can already find it. Subsequent
  applications reuse the matching instance according to `InstanceType`. Both existing and newly attached powers
  expose their predicted stacks through `CombatPredictionState.GetPowerAmount`. Hooks that read
  `PowerModel.Amount` directly see the instance's original amount.
- **Existing powers:** `ModifyPowerAmount` updates the shared shadow amount. After amount-change hooks, it calls
  `RemovePower` at zero stacks, or below zero for powers that disallow negative stacks. The simulator excludes
  removed instances from new listener passes and stacking lookups. Hooks that read live amounts or collections
  directly can still see the starting state.
- **History and duration:** new debuffs applied to player-side creatures during the enemy turn set
  `SkipNextDurationTick` on the prediction-owned instance. The simulator records `PowerReceived` for nonzero
  new applications and existing stack adjustments, including adjustments modified to zero. Each entry stores
  the change and the resulting stack count before follow-up hooks. Death's Door reads those entries alongside
  live history. The health bar uses the latest Doom total for each target, so an end-turn preview continued
  after a card or potion includes the action's Doom exactly once.
- **Lifecycle:** Newly applied enemy Plating stores the run's player count as its turn-start decrement.
  If the owner already holds all three melodies when Lullaby is applied, it marks that completion as paid.
  The card-play listener reads the same prediction-local set. Losing and regaining all three melodies can then
  trigger the power again.
  `PhantomBladesPower.AfterApplied` is explicitly ignored because it only notifies existing Shivs to flash changed
  keywords. Retain comes from the original read-only `TryModifyKeywordsInCombat` hook; no local keyword is written.
  `RemovePower` detaches the instance in the prediction before dispatching `AfterRemoved` with its old owner. The removed instance retains its last predicted amount.
- **Combat membership:** eligibility uses prediction-side membership because shadow removal leaves the live
  `Creature.CombatState` intact. This represents vanilla's default removal behavior, not removal with
  `unattach: false`, which retains the combat reference.
- **Presentation:** visual events, waits and intent presentation are intentionally omitted.

## Temporary powers

Temporary Strength, Dexterity, Focus and Thorns apply their underlying power in `BeforeApplied`, using the
target, modified amount, applier and card source of the temporary effect. Strength, Dexterity and Focus use
the sign defined by the temporary power. Thorns uses the amount directly. Later changes to the temporary
power's stacks flow through [the amount-change hook](../hooks/power-amount-hooks.md). Expiry happens during
[side turn end](../hooks/turn-end-hooks.md#aftersideturnend-listeners).

[Orb value calculation](../hooks/orb-hooks.md#modifyorbvalue-listeners) uses the Focus stacks present when the
orb effect resolves.

## Covered and Intercept

`CoveredPower.AfterApplied` finds or applies Intercept on the applier and adds the protected ally to
`InterceptPredictionState.CoveredCreatures`. Each ally counts once, even with multiple Covered instances
from the same applier. [Damage modifiers](../hooks/damage-modifier-hooks.md) and removal callbacks use the same set.

## Tank and Guarded

`TankPower.AfterApplied` applies Guarded to every other living player on the same side, using Tank's
predicted amount. Each Guarded instance records the Tank owner as its applier, so removing Tank or losing
that player clears only their protection. `GuardedPower.AfterApplied` only sets a display name and is skipped.

## AfterRemoved

| Removed power | Prediction effect |
| --- | --- |
| Burrowed, Sandpit | Burrowed clears the owner's block. Sandpit force-kills the target if both it and the old owner are alive. |
| Hex, Ringing, Tangled | Clear Hexed, Ringing or Entangled respectively from the old owner's combat cards. |
| Vital Spark | While the old owner is still in combat, clear Tainted from all players' combat cards. |
| Dampen | Restore the upgrade levels the live power saved for cards still present in the shadow piles. |
| Sword Sage | Subtract the removed stacks from each of the owner's Sovereign Blades' base replay counts. |
| Covered, Intercept, Tank | Removing the last Covered instance from the same applier drops the creature from its Intercept list. An empty list removes Intercept. Removing Intercept or Tank clears that owner's Covered or Guarded instances on teammates still in combat. |

Demon Form, Echo Form, Phantom Blades, Reaper Form, Serpent Form, Shrink, Slumber, and Void Form only update
visuals, sound or keyword-change notifications on removal. Their callbacks are explicitly ignored.
