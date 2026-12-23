using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;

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

        var bonus = roomType == RoomType.Elite ? PotionRewardOdds.eliteBonus * 0.5f : 0f;
        var dropped = odds._rng.NextFloat() < chance + bonus;
        odds.CurrentValue += dropped ? -0.1f : 0.1f;
        return dropped;
    }
}
