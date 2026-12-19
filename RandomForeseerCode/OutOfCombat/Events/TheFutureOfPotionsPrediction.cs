using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Events;

internal static class TheFutureOfPotionsPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(TheFutureOfPotions future, EventOption option)
    {
        if (option.TextKey != "THE_FUTURE_OF_POTIONS.pages.INITIAL.options.POTION")
        {
            return [];
        }

        var player = future.Owner!;
        var index = future.CurrentOptions.ToList().IndexOf(option);
        var potion = player.Potions.ElementAtOrDefault(index);
        var cardTypes = future._cardTypes;
        if (potion == null || cardTypes == null || !cardTypes.TryGetValue(potion, out var cardType))
        {
            return [];
        }

        var targetRarity = potion.Rarity switch
        {
            PotionRarity.Rare or PotionRarity.Event => CardRarity.Rare,
            PotionRarity.Uncommon => CardRarity.Uncommon,
            _ => CardRarity.Common
        };

        var bundles = CardRewardPrediction.PredictCustom(
            player,
            (context, copy) =>
            {
                var reward = CardRewardMirrors.Create(context, CreateOptions(copy), 3, copy);
                reward.AfterGenerated += () =>
                {
                    foreach (var card in reward.Cards)
                    {
                        CardCmd.Upgrade(card);
                    }
                };

                return RewardsCmdMirrors.OfferCustom(context, copy, [reward]);
            },
            PredictLegacy);
        return [.. bundles.SelectMany(cards => cards).ToPredictionHoverTips()];

        CardCreationOptions CreateOptions(Player owner) =>
            CardCreationOptions.ForNonCombatWithUniformOdds(
                    [owner.Character.CardPool],
                    card => card.Rarity == targetRarity && card.Type == cardType)
                .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);

        IReadOnlyList<IReadOnlyList<CardModel>> PredictLegacy()
        {
            var options = CreateOptions(player).WithFlags(CardCreationFlags.IsCardReward);
            var cards = CardRewardPrediction.PredictCards(player, 3, options);
            foreach (var card in cards)
            {
                CardPreviewUtils.UpgradeCard(card);
            }

            return [cards];
        }
    }
}
