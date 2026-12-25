using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;

namespace RandomForeseer.Common.Mirrors;

/// <summary>Mirrors <see cref="PotionFactory"/> using the caller's prediction RNG.</summary>
/// <remarks>
/// Roll locally because patches on generation methods can advance external run state
/// even when the RNG is a clone.
/// </remarks>
internal static class PotionFactoryMirrors
{
    /// <summary>Draws one mutable potion for a direct grant, or returns null if a provider cannot predict it.</summary>
    public static PotionModel? CreateRandomPotion(
        RandomPotionContext selection,
        Rng rng,
        DecisionProviders<RunDecisionProvider>? providers)
    {
        var decision = providers?.Invoke(
            selection,
            static (provider, draw) => provider.PickRandomPotion(draw)) ?? default;
        return decision.Kind switch
        {
            DecisionKind.Unsupported => null,
            DecisionKind.Handled => CreatePreview(decision.Value),
            _ => CreatePreview(DrawByRarity(selection.Candidates, rng))
        };
    }

    /// <summary>Notifies run providers after a successful grant and before acquisition hooks.</summary>
    public static bool NotifyRandomPotionProcured(
        RandomPotionContext selection,
        PotionModel potion,
        DecisionProviders<RunDecisionProvider>? providers) =>
        providers?.Notify(
            selection,
            potion,
            static (provider, context, acquired) => provider.OnRandomPotionProcured(context, acquired)) ?? true;

    /// <summary>Creates an isolated mutable potion for prediction.</summary>
    public static PotionModel CreatePreview(PotionModel canonical)
    {
        // ToMutable can retain cached canonical variables. Formatting the tip writes energy icon prefixes.
        var potion = canonical.ToMutable();
        potion._dynamicVars = potion._dynamicVars?.Clone(potion);
        return potion;
    }

    /// <summary>Mirrors candidate filtering in <see cref="PotionFactory.CreateRandomPotionInCombat"/>.</summary>
    public static IReadOnlyList<PotionModel> GetInCombatOptions(Player player) =>
        [.. PotionFactory.GetPotionOptions(player).Where(potion => potion.CanBeGeneratedInCombat)];

    /// <summary>Mirrors candidate filtering in <see cref="PotionFactory.CreateRandomPotionsOutOfCombat"/>.</summary>
    public static IReadOnlyList<PotionModel> GetOutOfCombatOptions(
        Player player,
        IEnumerable<PotionModel>? blacklist = null)
    {
        var options = PotionFactory.GetPotionOptions(player);
        if (blacklist != null)
        {
            // Even an empty blacklist makes Except remove duplicate pool entries.
            options = options.Except(blacklist);
        }

        return [.. options];
    }

    /// <summary>Mirrors <see cref="PotionFactory.CreateRandomPotionsOutOfCombat"/> for one batch.</summary>
    public static IReadOnlyList<PotionModel> CreateRandomPotionsOutOfCombat(Player player, int count, Rng rng) =>
        CreateRandomPotions(PotionFactory.GetPotionOptions(player), count, rng);

    /// <summary>Mirrors <see cref="PotionFactory.CreateRandomPotions"/>.</summary>
    public static IReadOnlyList<PotionModel> CreateRandomPotions(
        IEnumerable<PotionModel> candidates,
        int count,
        Rng rng)
    {
        var options = candidates.ToList();
        List<PotionModel> potions = [];
        for (var i = 0; i < count; i++)
        {
            var potion = DrawByRarity(options, rng);
            potions.Add(potion);
            options.Remove(potion);
        }

        return potions;
    }

    /// <summary>Mirrors one draw in <see cref="PotionFactory.CreateRandomPotions"/>.</summary>
    public static PotionModel DrawByRarity(IReadOnlyList<PotionModel> options, Rng rng)
    {
        var rarity = rng.NextFloat() switch
        {
            <= PotionFactory._rareThreshold => PotionRarity.Rare,
            <= PotionFactory._uncommonThreshold => PotionRarity.Uncommon,
            _ => PotionRarity.Common
        };

        return rng.NextItem(options.Where(potion => potion.Rarity == rarity))
               ?? throw new InvalidOperationException($"No available potion of rarity {rarity}.");
    }
}
