using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Events;

internal static class ColorfulPhilosophersPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(ColorfulPhilosophers colorfulPhilosophers, EventOption option)
    {
        const string prefix = "COLORFUL_PHILOSOPHERS.pages.INITIAL.options.";
        if (!option.TextKey.StartsWith(prefix, StringComparison.Ordinal))
        {
            return [];
        }

        var player = colorfulPhilosophers.Owner!;
        var pool = player.UnlockState.CharacterCardPools
            .FirstOrDefault(pool =>
                option.TextKey.EndsWith(pool.EnergyColorName.ToUpperInvariant(), StringComparison.Ordinal));
        if (pool == null)
        {
            return [];
        }

        var count = colorfulPhilosophers.DynamicVars.Cards.IntValue;
        CardRarity[] rarities = [CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare];
        var bundles = CardRewardPrediction.PredictCustom(
            player,
            (context, copy) =>
            {
                List<Reward> rewards = [];
                foreach (var rarity in rarities)
                {
                    rewards.Add(CardRewardMirrors.Create(context, CreateOptions(rarity), count, copy));
                }

                return RewardsCmdMirrors.OfferCustom(context, copy, rewards);
            },
            PredictLegacy);
        return [.. bundles.ToPredictionCardBundleHoverTips()];

        CardCreationOptions CreateOptions(CardRarity rarity) =>
            new CardCreationOptions(
                    [pool],
                    CardCreationSource.Other,
                    CardRarityOddsType.Uniform,
                    card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);

        IReadOnlyList<IReadOnlyList<CardModel>> PredictLegacy()
        {
            var context = new RunPredictionContext(player);
            return rarities
                .Select(rarity => CardRewardPrediction.PredictCards(
                    context,
                    count,
                    CreateOptions(rarity).WithFlags(CardCreationFlags.IsCardReward)))
                .ToArray();
        }
    }
}
