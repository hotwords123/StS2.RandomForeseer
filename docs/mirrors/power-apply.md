# Power command mirrors

`CombatPredictionSimulator.ApplyPower`, `ModifyPowerAmount` and `RemovePower` mirror the prediction-relevant parts of `PowerCmd`.
Power amounts use shared prediction state; the full power domain is not yet simulated.
Hook coverage is documented in [Power amount hooks](../hooks/power-amount-hooks.md).

## Differences and known limitations

- **New powers:** application saves the shadow amount on the returned instance, but does not add it to a predicted
  collection or assign its `Owner`. The immediate caller can read that amount; later collection lookups cannot
  discover the instance, so repeated applications do not stack on a power created earlier in the prediction.
- **Existing powers:** `ModifyPowerAmount` updates the shared shadow amount. After amount-change hooks, it calls
  `RemovePower` at zero stacks, or below zero for powers that disallow negative stacks. The simulator excludes
  removed instances from new listener passes and stacking lookups. Hooks that read live amounts or collections
  directly can still see the starting state.
- **History and duration:** `PowerReceived` history and `SkipNextDurationTick` are not simulated. Consumers of
  these values need prediction-aware implementations.
- **Lifecycle:** `BeforeApplied` and `AfterApplied` use registries; unsupported overrides record risk.
  `PhantomBladesPower.AfterApplied` is explicitly ignored because it only notifies existing Shivs to flash changed
  keywords. Retain comes from the original read-only `TryModifyKeywordsInCombat` hook; no local keyword is written.
  `RemovePower` detaches the instance in the prediction before dispatching `AfterRemoved` with its old owner. The removed instance retains its last predicted amount.
  Direct removal records incomplete risk because original model events and live collection reads remain outside this path.
  BurrowedPower clears the old owner's remaining block. SandpitPower force-kills its target if both the old owner and target are alive.
- **Combat membership:** eligibility uses prediction-side membership because shadow removal leaves the live
  `Creature.CombatState` intact. This represents vanilla's default removal behavior, not removal with
  `unattach: false`, which retains the combat reference.
- **Presentation:** visual events, waits and intent presentation are intentionally omitted.

Successful power applications and nonzero integer amount changes retain `MethodMirrorIncomplete` risk because
collection changes and live-state consumers remain unsupported. Updating a shadow amount alone does not
make subsequent predictions fully reliable.
