using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;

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
        var options = EventCardRewardOptions.PotionTrade(future, option);
        if (options == null)
        {
            return [];
        }

        var cards = CardRewardPrediction.PredictCards(player, 3, options.WithFlags(CardCreationFlags.IsCardReward));
        foreach (var card in cards)
        {
            CardPreviewUtils.UpgradeCard(card);
        }

        return [.. cards.ToPredictionHoverTips()];
    }
}
