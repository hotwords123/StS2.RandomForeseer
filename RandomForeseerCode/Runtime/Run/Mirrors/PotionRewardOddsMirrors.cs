using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;
using RandomForeseer.Api;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class PotionRewardOddsMirrors
{
    /// <summary>Mirrors <see cref="PotionRewardOdds.Roll"/>.</summary>
    public static bool Roll(RunContext context, Player player, RoomType roomType)
    {
        context.RequirePredictionPlayer(player);

        // Patches on Roll can redirect the draw to a live run's RNG.
        var odds = player.PlayerOdds.PotionReward;
        var chance = odds.CurrentValue;
        if (context.IterateHookListeners().Any(listener => listener.ShouldForcePotionReward(player, roomType)))
        {
            return true;
        }

        chance += roomType == RoomType.Elite ? PotionRewardOdds.eliteBonus * 0.5f : 0f;
        var decision = context.RunDecisionProviders?.Invoke(
            new PotionRewardRollContext(player, chance),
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
