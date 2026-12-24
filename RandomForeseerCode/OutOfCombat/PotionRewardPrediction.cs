using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class PotionRewardPrediction
{
    public static PotionModel? PickPotion(RunPredictionContext context, Rng? rng = null)
    {
        var candidates = PotionFactoryMirrors.GetOutOfCombatOptions(context.Player, null);
        var decision = context.DecisionProviders?.Invoke(
            new PotionRewardContext(context.Player, candidates),
            static (provider, reward) => provider.PickPotionReward(reward)) ?? default;

        return decision.Kind switch
        {
            DecisionKind.Handled => decision.Value,
            DecisionKind.Unsupported => null,
            _ => PotionFactoryMirrors.DrawByRarity(candidates, rng ?? context.Rng.Rewards)
        };
    }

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
