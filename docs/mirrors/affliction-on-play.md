# Affliction OnPlay mirror

## Vanilla entry

StS2 v0.111.0 calls `AfflictionModel.OnPlay(PlayerChoiceContext, Creature?)` after the card and enchantment `OnPlay` bodies. `CardModel.OnPlayWrapper` captures the current affliction, invokes it with the resolved card target, and stops the remaining lifecycle if the owner dies.

All current production afflictions inherit the empty base `OnPlay` implementation.
