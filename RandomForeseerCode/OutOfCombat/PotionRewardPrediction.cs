using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class PotionRewardPrediction
{
    public static PotionModel? PickPotion(RunPredictionContext context, Rng? rng = null) =>
        PotionRewardMirrors.PickPotion(context.Player, rng ?? context.Rng.Rewards, context.DecisionProviders);

    public static IReadOnlyList<PotionModel> Generate(RunPredictionContext context, int count, Rng? rng = null)
    {
        // Each reward is populated independently, so the same potion can appear more than once.
        var potions = new List<PotionModel>(count);
        for (var i = 0; i < count; i++)
        {
            if (PickPotion(context, rng) is { } potion)
            {
                potions.Add(PotionFactoryMirrors.CreatePreview(potion));
            }
        }

        return potions;
    }
}
