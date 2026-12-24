using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Api;
using RandomForeseer.Common;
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
    public static void Populate(PotionReward reward, RunContext context)
    {
        if (reward.Potion != null)
        {
            return;
        }

        var rng = reward._rngOverride ?? reward.Player.PlayerRng.Rewards;
        if (PickPotion(reward.Player, rng, context.DecisionProviders) is { } potion)
        {
            reward.Potion = PotionFactoryMirrors.CreatePreview(potion);
        }
    }

    /// <summary>Returns the canonical potion for one reward, or null to omit this offer.</summary>
    private static PotionModel? PickPotion(
        Player player,
        Rng rng,
        DecisionProviders<RunDecisionProvider>? providers)
    {
        var candidates = PotionFactoryMirrors.GetOutOfCombatOptions(player, null);
        var decision = providers?.Invoke(
            new PotionRewardContext(player, candidates),
            static (provider, context) => provider.PickPotionReward(context)) ?? default;

        switch (decision.Kind)
        {
            case DecisionKind.Handled:
                return decision.Value;

            case DecisionKind.Unsupported:
                return null;
        }

        return PotionFactoryMirrors.DrawByRarity(candidates, rng);
    }
}
