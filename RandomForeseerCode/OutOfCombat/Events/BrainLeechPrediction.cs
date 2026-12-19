using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run.Mirrors;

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
        var player = brainLeech.Owner!;
        var count = brainLeech.DynamicVars["RewardCount"].IntValue;
        return CardRewardPrediction.PredictCustom(
            player,
            (context, copy) =>
            {
                List<Reward> rewards = [];
                for (var i = 0; i < count; i++)
                {
                    var reward = CardRewardMirrors.Create(context, CreateOptions(), 3, copy);
                    rewards.AddRange(RewardsCmdMirrors.OfferCustom(context, copy, [reward]));
                }

                return rewards;
            },
            () => OutOfCombatPredictionUtils.PredictCardRewardBundles(player, count, 3, CreateOptions));

        static CardCreationOptions CreateOptions() =>
            CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()])
                .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);
    }
}
