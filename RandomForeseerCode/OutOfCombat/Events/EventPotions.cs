using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;
using RandomForeseer.Common;

namespace RandomForeseer.OutOfCombat.Events;

internal static class EventPotions
{
    /// <summary>Returns a canonical potion without a rarity roll. Supply the prediction's current Rewards RNG.</summary>
    public static PotionModel? PickUniformPotion(
        EventModel source,
        Rng rng,
        DecisionProviders<RunDecisionProvider>? providers,
        PotionRarity? rarity = null)
    {
        var options = PotionFactory.GetPotionOptions(source.Owner!);
        if (rarity != null)
        {
            options = options.Where(potion => potion.Rarity == rarity);
        }

        var candidates = options.ToArray();
        if (candidates.Length == 0)
        {
            return null;
        }

        var decision = providers?.Invoke(
            new UniformPotionContext(source, candidates),
            static (provider, draw) => provider.PickUniformPotion(draw)) ?? default;

        return decision.Kind switch
        {
            DecisionKind.Handled => decision.Value,
            DecisionKind.Unsupported => null,
            _ => rng.NextItem(candidates)
        };
    }
}
