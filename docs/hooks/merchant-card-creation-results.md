# Merchant card creation result hook

Simulation-facing hook facade: `OutOfCombat/Mirrors/HookMirrors.cs`.

Mirror files:

- `OutOfCombat/Mirrors/Hooks/CardCreation/ModifyMerchantCardCreationResultsMirrors.cs`
- `OutOfCombat/Mirrors/Hooks/CardCreation/CardCreationResultUtils.cs`

## Hook spec

- `AbstractModel.ModifyMerchantCardCreationResults(Player, List<CardCreationResult>)`
- `AbstractModel.ModifyMerchantCardPool(Player, IEnumerable<CardModel>)`
- `AbstractModel.ModifyMerchantCardRarity(Player, CardRarity)`
- `AbstractModel.ModifyMerchantPrice(Player, MerchantEntry, decimal)`
- `AbstractModel.ShouldRefillMerchantEntry(MerchantEntry, Player)`

Vanilla dispatches this hook after the merchant card and its otherwise ineffective upgrade roll are generated, and
before the entry price is rolled. The original listeners clone cards through the live `RunState`, so merchant restock
prediction uses registered mirrors against detached preview cards.

## Listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `FrozenEgg` | 冻结之蛋 | Upgrades generated Power cards. | Implemented. |
| `MoltenEgg` | 熔火之蛋 | Upgrades generated Attack cards. | Implemented. |
| `ToxicEgg` | 毒素之蛋 | Upgrades generated Skill cards. | Implemented. |
| `FresnelLens` | 菲涅耳透镜 | Adds Nimble to valid generated cards. | Implemented. |

## Parity notes

- StS2 v0.113.0 applies the merchant pool hook and `CardFactory.FilterForRun` before excluding inventory cards.
  Restock prediction follows this order, so a pool hook cannot reintroduce a blacklisted card. Merchant rarity,
  card selection, the otherwise ineffective upgrade roll, and pricing all use the cloned `Shops` RNG. Relic restock
  rarity also uses `Shops`; obtaining the purchased relic is still simulated before generating the replacement.
- The three Egg handlers intentionally do not apply the card-reward-only `NoHookUpgrades` gate; vanilla merchant
  creation invokes their merchant override unconditionally for the owning player.
- Egg upgrades and Fresnel Lens enchantment reuse `CardCreationResultUtils`, shared with the card reward
  mirrors while each hook retains its own applicability gates.
- Merchant upgrade odds use the same hook as card rewards.
- Merchant restock prediction records unsupported risk in its context but does not display a separate risk tip.

## Mock model list

- None.
