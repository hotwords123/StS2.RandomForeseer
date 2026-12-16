# Energy hooks

Mirror files: `InCombat/Mirrors/Hooks/Energy/`, `InCombat/Mirrors/Shared/BlackHolePowerMirrors.cs`,
`InCombat/Simulation/SimPlayerCombatState.cs`, `CombatPredictionSimulator.Energy.cs` and `CombatPredictionSimulator.Card.cs`.

## Hook specs

- `AbstractModel.ModifyEnergyGain(Player, decimal)`
- `AbstractModel.AfterModifyingEnergyGain()`
- `AbstractModel.AfterEnergySpent(CardModel, int)`
- `AbstractModel.AfterStarsSpent(int, Player)`
- `AbstractModel.AfterStarsGained(int, Player)`
- `AbstractModel.ShouldGainStars(decimal, Player)`
- `AbstractModel.ShouldPayExcessEnergyCostWithStars(Player)`

## Current mirror behavior

`SimPlayerCombatState` starts with the player's current energy and stars. Manual payment runs inside the card's
action frame, before it moves into Play. Damage triggered by gaining Block during payment belongs to that action.

1. Compute both costs. Each missing energy paid with stars adds two stars to the card's star cost.
2. Capture energy X, record and deduct positive energy costs, then dispatch `AfterEnergySpent` even for zero energy.
3. Set `LastStarsSpent`. For a positive combined cost, deduct stars, record the actual delta and dispatch
   `AfterStarsSpent` once for the entire payment.

Replays share the payment. Auto-play can capture X from the updated resources but spends neither energy nor stars.
Each resource hook takes a fresh pass over combat listeners in game order.

`GainEnergy` mirrors the prediction-relevant part of `PlayerCmd.GainEnergy`: it ignores non-positive gain, runs the
manual `HookMirrors.ModifyEnergyGain` listener pass, and adds the modified positive amount to shadow energy with
vanilla's current energy clamp. It intentionally does not call `Hook.AfterModifyingEnergyGain`; reviewed vanilla after
listeners only flash UI and do not mutate prediction-relevant state.

`LoseEnergy` mirrors `PlayerCmd.LoseEnergy`'s state change directly. Vanilla energy loss does not run an energy-gain modifier hook.

`GainStars` rejects both ending and fully ended shadow combats, matching `ShouldSkipCombatEffect`. Combat setup
remains outside prediction entry scope, so the live `IsStarting` exemption does not require an extra simulator phase.
After `ShouldGainStars` allows a gain, history records the actual change after clamping for Radiate.
`AfterStarsGained` receives the requested amount cast to an integer, even when stars are already capped.

## Spending and star gain listeners

| Hook | Model | Prediction behavior |
| --- | --- | --- |
| `AfterEnergySpent` | `OrbitPower` / 环绕轨道 | Each instance starts from its own energy and trigger counters. Each new group of four energy spent refunds energy equal to its predicted stacks through `GainEnergy`, before subsequent auto-plays capture X. |
| `AfterStarsSpent` | `MiniRegent` / 迷你储君 | The owner's first star payment this turn grants Strength before the card attacks. The prediction starts from the relic's current used flag. |
| `AfterStarsSpent` | `ChildOfTheStarsPower` / 群星之子 | Grants unpowered Block equal to predicted stacks times stars spent by the owner. |
| `AfterStarsSpent` | `GalacticDust` / 星系尘埃 | Adds stars to the relic's predicted progress, grants one combined unpowered Block gain for all thresholds crossed and keeps the remainder. |
| `AfterStarsGained` | `BlackHolePower` / 黑洞 | Each positive gain by the owner deals unpowered damage to all hittable enemies. A card that also spent stars can trigger a separate hit [after its last play](card-play-hooks.md). |
| `AfterStarsGained` | `SkillRegent2Achievement` | Ignored because it only unlocks an achievement. |

## ModifyEnergyGain listeners

| Model | 中文名 | Original effect | Current mirror status |
| --- | --- | --- | --- |
| `NoEnergyGainPower` | 无法获得能量 | Sets owner energy gain to 0. | Implemented by `HookMirrors.ModifyEnergyGain`. The after hook is intentionally omitted because it only flashes UI. |

`ShouldPayExcessEnergyCostWithStars` has no vanilla overrides. The listener pass short-circuits on the first
affirmative result.

## Energy state callers

| Source | 中文名 | Mirror status |
| --- | --- | --- |
| `AutomationPower` | 自动化 | Gains energy when the prediction-local draw counter reaches its threshold. |
| `Void` | 虚空 | Loses energy when the drawn card is this Void. |
| `DrumOfBattle` | 战鼓 | Gains energy once per predicted generated play. |
| `GremlinHorn` | 地精之角 | Gains energy before drawing, matching vanilla order. |
| `PlasmaOrb` | 等离子 | Gains energy on direct passive/evoke simulation. |
| `TheSealedThronePower` | 封印王座 | Gains stars before each owner card through simulator `GainStars`. |
| `PaelsTears` | 佩尔之泪 | Records the leftover-energy predicate prediction-locally; the later turn-start gain is outside the current end-turn prediction boundary. |
| `HelixDrill` | 螺旋钻击 | Combines vanilla and prediction-local energy-spent history, then excludes the current card's resolved energy value. |
| `Radiate` | 辐射 | Combines positive vanilla and prediction-local star modifications from the current turn. |
