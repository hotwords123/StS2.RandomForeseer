using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rooms;

namespace RandomForeseer.OutOfCombat.Mirrors;

/// <summary>Mirrors <see cref="PotionRewardOdds"/>.</summary>
internal static class PotionRewardOddsMirrors
{
    /// <summary>Mirrors <see cref="PotionRewardOdds.Roll"/> on prediction-owned odds and their reward RNG.</summary>
    public static bool Roll(PotionRewardOdds odds, Player player, RoomType roomType)
    {
        // Patches on Roll may use the player's live run instead of the copied odds' RNG.
        var chance = odds.CurrentValue;
        if (HookMirrors.ShouldForcePotionReward(player, roomType))
        {
            return true;
        }

        var bonus = roomType == RoomType.Elite ? PotionRewardOdds.eliteBonus * 0.5f : 0f;
        var dropped = odds._rng.NextFloat() < chance + bonus;
        odds.CurrentValue += dropped ? -0.1f : 0.1f;
        return dropped;
    }
}
