using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat.Events;

internal static class BrainLeechPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(BrainLeech brainLeech, EventOption option)
    {
        var player = brainLeech.Owner!;
        return option.TextKey switch
        {
            "BRAIN_LEECH.pages.INITIAL.options.SHARE_KNOWLEDGE" =>
                [.. CardRewardPrediction.PredictStandalone(
                    player,
                    brainLeech.DynamicVars["FromCardChoiceCount"].IntValue,
                    CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool])).ToPredictionHoverTips()],
            "BRAIN_LEECH.pages.INITIAL.options.RIP" =>
                [.. PredictRip(brainLeech).ToPredictionCardBundleHoverTips()],
            _ => []
        };
    }

    private static IReadOnlyList<IReadOnlyList<CardModel>> PredictRip(BrainLeech brainLeech)
    {
        var offers = Enumerable.Range(0, brainLeech.DynamicVars["RewardCount"].IntValue)
            .Select(_ => CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()])
                .WithFlags(CardCreationFlags.NoRarityModification |
                           CardCreationFlags.NoCardPoolModifications |
                           CardCreationFlags.IsCardReward))
            .ToArray();
        return CardRewardPrediction.PredictSequence(brainLeech.Owner!, 3, offers);
    }
}
