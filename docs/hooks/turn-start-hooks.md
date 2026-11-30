# Turn start hooks

The end-turn simulator snapshots the enemies starting the turn. It dispatches `BeforeSideTurnStart`, clears each participant's block when allowed, then dispatches `AfterSideTurnStart` in listener order. A fresh listener pass handles `AfterSideTurnStartLate`. The simulator checks victory before resolving enemy intents.

| Stage | Vanilla listener | Predicted effect |
| --- | --- | --- |
| Before turn start | HardenedShellPower | Reset the damage cap counter shared with the HP-loss mirror and restore normal HP display. |
| Clear block | ShouldClearBlock | Query the [block listeners](block-hooks.md) for each participant. Burrowed preserves its owner's block. Clearing block at turn start does not trigger block-break effects. |
| After turn start | SlowPower | Reset the counter used by card-play and damage mirrors. |
| After turn start | PlatingPower | From round two onward, decrease existing Plating by its configured multiplayer decrement. Its opening block is granted on the player side. |
| After turn start | PoisonPower | Count Accelerant on living opponents once, deal unblockable, unpowered damage per trigger, and decrement poison after surviving each hit. Damage tips include poison. The native poison segment displays the owner's poison damage on its health bar. |
| Late | SandpitPower | Decrement each countdown. On expiry, apply its forced kill if the owner and target survive. Player death handles Osty. A forced kill affects subsequent actions and victory checks without creating a damage hit. |

The scope is the enemy side. Vanilla consumers of `AmountOnTurnStart` act on player turns. Barricade, Blur and Sturdy Clamp retain player block. Vanilla `AfterPreventingBlockClear` and `AfterBlockCleared` listeners affect player owners. Other vanilla start listeners require a player participant or the player side, including Rampart's block for Turret Operator. The enemy-only registries dispatch the reviewed entries and skip unregistered listeners.

Power changes reuse the simulator's amount-change hooks and shadow amounts. When Sandpit expires, `RemovePower` dispatches its `AfterRemoved` mirror. See [Power command mirrors](../mirrors/power-apply.md) for lifecycle coverage.
