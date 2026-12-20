using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.OutOfCombat.Events;

/// <summary>Creates fresh options for the supplied player on each prediction attempt.</summary>
internal static class EventCardRewardOptions
{
    public const string PhilosopherPrefix = "COLORFUL_PHILOSOPHERS.pages.INITIAL.options.";

    public static CardCreationOptions BrainLeechRip() =>
        CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()])
            .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);

    public static IEnumerable<CardCreationOptions> PhilosopherRewards(Player player, string key)
    {
        var pool = player.UnlockState.CharacterCardPools
            .FirstOrDefault(pool => key.EndsWith(pool.EnergyColorName.ToUpperInvariant(), StringComparison.Ordinal));
        if (pool == null)
        {
            yield break;
        }

        foreach (var rarity in new[] { CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare })
        {
            yield return new CardCreationOptions(
                    [pool],
                    CardCreationSource.Other,
                    CardRarityOddsType.Uniform,
                    card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);
        }
    }

    public static CardCreationOptions? PotionTrade(TheFutureOfPotions future, EventOption option)
    {
        // All trade options share a key. Their order matches the player's potions.
        var player = future.Owner!;
        var index = future.CurrentOptions.IndexOf(option);
        var potion = player.Potions.ElementAtOrDefault(index);
        var cardTypes = future._cardTypes;
        if (potion == null || cardTypes == null || !cardTypes.TryGetValue(potion, out var cardType))
        {
            return null;
        }

        var targetRarity = potion.Rarity switch
        {
            PotionRarity.Rare or PotionRarity.Event => CardRarity.Rare,
            PotionRarity.Uncommon => CardRarity.Uncommon,
            _ => CardRarity.Common
        };

        return CardCreationOptions.ForNonCombatWithUniformOdds(
                [player.Character.CardPool],
                card => card.Rarity == targetRarity && card.Type == cardType)
            .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);
    }
}
