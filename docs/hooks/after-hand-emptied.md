# AfterHandEmptied

`CombatPredictionSimulator.CheckForEmptyHand` checks the predicted hand at two points in a running combat.

- A card checks its original owner's hand after moving to its result pile, before clearing temporary costs.
- A potion checks its owner's hand after [the post-use callbacks](potion-use-hooks.md).

Each player's effect depth covers the entire card play series, including its before and after hooks, or the
potion's `OnUse` body. A nested effect for the same player skips the check while an outer effect is running.
For example, the first card played by Cascade can leave the hand empty while the second card draws. Only
Cascade's final hand determines whether Unceasing Top triggers.

## Listener

`AfterHandEmptiedMirrors` dispatches in combat listener order. Unceasing Top (不休陀螺) checks the owner and
the predicted player phase with `UnceasingTop.IsValidPhase`. In `AutoPrePlay`, `Play` or `AutoPostPlay`, it
attempts one [normal draw](should-draw.md), including [draw callbacks](after-card-drawn.md).

End-turn auto-plays run in `AutoPostPlay`. All players ending their turns then enter `End` before
[Screaming Flagon checks the hand](turn-end-hooks.md). Flushing the hand does not trigger a check.
Players enter `None` on the enemy turn. The separate check at the start of the next player turn is outside
the current forecast.
