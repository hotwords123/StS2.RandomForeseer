using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="PotionReward"/> for custom reward pages.</summary>
/// <remarks>Both factories call vanilla constructors so constructor patches still run. Isolate any future conflicts here.</remarks>
internal static class PotionRewardMirrors
{
    /// <summary>Mirrors <see cref="PotionReward(Player)"/>.</summary>
    public static PotionReward Create(Player player) => new(player);

    /// <summary>Mirrors <see cref="PotionReward(PotionModel, Player)"/>.</summary>
    public static PotionReward Create(PotionModel potion, Player player) => new(potion, player);

    /// <summary>Mirrors <see cref="PotionReward.Populate"/>.</summary>
    public static void Populate(PotionReward reward)
    {
        var rng = reward._rngOverride ?? reward.Player.PlayerRng.Rewards;
        reward.Potion ??= PotionFactoryMirrors.CreatePreview(
            PotionFactoryMirrors.CreateRandomPotionOutOfCombat(reward.Player, rng));
    }
}
