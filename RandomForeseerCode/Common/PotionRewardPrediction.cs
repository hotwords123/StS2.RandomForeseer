using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.Common;

internal static class PotionRewardPrediction
{
    public static IReadOnlyList<PotionModel> Generate(Player player, int count, Rng rng)
    {
        // Each reward is populated independently, so the same potion can appear more than once.
        return Enumerable.Range(0, count)
            .Select(_ => PotionFactoryMirrors.CreateRandomPotionOutOfCombat(player, rng))
            .ToList();
    }
}
