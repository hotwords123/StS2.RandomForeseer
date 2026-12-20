using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.PotionPools;
using MegaCrit.Sts2.Core.Random;

namespace RandomForeseer.Common.Mirrors;

/// <summary>Mirrors <see cref="PotionFactory"/> using the caller's prediction RNG.</summary>
/// <remarks>
/// Factory patches can advance external run state through the player even when the RNG is a clone.
/// Return canonical models and let the caller handle acquisition or presentation.
/// </remarks>
internal static class PotionFactoryMirrors
{
    /// <summary>Creates an isolated mutable instance for reward and shop previews.</summary>
    public static PotionModel CreatePreview(PotionModel canonical)
    {
        // ToMutable can retain cached canonical variables. Formatting the tip writes energy icon prefixes.
        var potion = canonical.ToMutable();
        potion._dynamicVars = potion._dynamicVars?.Clone(potion);
        return potion;
    }

    /// <summary>Mirrors <see cref="PotionFactory.CreateRandomPotionInCombat"/>.</summary>
    public static PotionModel CreateRandomPotionInCombat(Player player, Rng rng)
    {
        var options = GetPotionOptions(player).Where(potion => potion.CanBeGeneratedInCombat).ToList();
        return DrawByRarity(options, rng);
    }

    /// <summary>Mirrors <see cref="PotionFactory.CreateRandomPotionOutOfCombat"/>.</summary>
    public static PotionModel CreateRandomPotionOutOfCombat(
        Player player,
        Rng rng,
        IEnumerable<PotionModel>? blacklist = null) =>
        DrawByRarity(GetOutOfCombatOptions(player, blacklist), rng);

    /// <summary>Mirrors candidate filtering in <see cref="PotionFactory.CreateRandomPotionsOutOfCombat"/>.</summary>
    public static IReadOnlyList<PotionModel> GetOutOfCombatOptions(
        Player player,
        IEnumerable<PotionModel>? blacklist)
    {
        var options = GetPotionOptions(player);
        if (blacklist != null)
        {
            // Even an empty blacklist makes Except remove duplicate pool entries.
            options = options.Except(blacklist);
        }

        return [.. options];
    }

    /// <summary>Mirrors <see cref="PotionFactory.CreateRandomPotionsOutOfCombat"/> for one batch.</summary>
    public static IReadOnlyList<PotionModel> CreateRandomPotionsOutOfCombat(Player player, int count, Rng rng)
    {
        var options = GetPotionOptions(player).ToList();
        List<PotionModel> potions = [];
        for (var i = 0; i < count; i++)
        {
            var potion = DrawByRarity(options, rng);
            potions.Add(potion);
            options.Remove(potion);
        }

        return potions;
    }

    /// <summary>Events that choose directly from the unlocked pool skip the rarity roll.</summary>
    public static PotionModel[] GetUniformPotionOptions(Player player, PotionRarity? rarity = null)
    {
        var options = GetPotionOptions(player);
        if (rarity != null)
        {
            options = options.Where(potion => potion.Rarity == rarity);
        }

        return [.. options];
    }

    /// <summary>Mirrors <see cref="PotionFactory.GetPotionOptions"/>.</summary>
    private static IEnumerable<PotionModel> GetPotionOptions(Player player) =>
        player.Character.PotionPool.GetUnlockedPotions(player.UnlockState)
            .Concat(ModelDb.PotionPool<SharedPotionPool>().GetUnlockedPotions(player.UnlockState));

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
