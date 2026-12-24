using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;
using RandomForeseer.Api;

namespace RandomForeseer.OutOfCombat.Mirrors;

/// <summary>Mirrors <see cref="PotionRewardOdds"/>.</summary>
internal static class PotionRewardOddsMirrors
{
    /// <summary>Mirrors <see cref="PotionRewardOdds.Roll"/> on prediction-owned odds and their reward RNG.</summary>
    public static bool Roll(RunPredictionContext context, RoomType roomType)
    {
        // Patches on Roll may use the player's live run instead of the copied odds' RNG.
        var odds = context.PotionRewardOdds;
        var chance = odds.CurrentValue;
        if (HookMirrors.ShouldForcePotionReward(context.Player, roomType))
        {
            return true;
        }

        chance += roomType == RoomType.Elite ? PotionRewardOdds.eliteBonus * 0.5f : 0f;
        var decision = context.DecisionProviders?.Invoke(
            new PotionRewardRollContext(context.Player, chance),
            static (provider, roll) => provider.RollPotionReward(roll)) ?? default;

        if (decision.Kind == DecisionKind.Unsupported)
        {
            // Skipping the roll must not count as a failed drop for the next combat.
            return false;
        }

        var dropped = decision.Kind == DecisionKind.Handled
            ? decision.Value
            : odds._rng.NextFloat() < chance;
        odds.CurrentValue += dropped ? -0.1f : 0.1f;
        return dropped;
    }
}
