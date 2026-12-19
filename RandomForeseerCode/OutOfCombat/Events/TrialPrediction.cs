using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Events;

internal static class TrialPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(Trial trial, EventOption option)
    {
        var player = trial.Owner!;
        return option.TextKey switch
        {
            "TRIAL.pages.MERCHANT.options.GUILTY" =>
                OutOfCombatPredictionUtils.RelicTipsWithPickup(
                    player,
                    OutOfCombatPredictionUtils.PredictRelicRewards(player, 2, trial.Rng.Clone())),
            "TRIAL.pages.NONDESCRIPT.options.GUILTY" =>
                [.. PredictNondescriptGuilty(trial).ToPredictionCardBundleHoverTips()],
            "TRIAL.pages.NONDESCRIPT.options.INNOCENT" =>
                [.. PredictNondescriptInnocent(trial).ToPredictionCardBundleHoverTips(PredictionCardBundleKind.Transform)],
            _ => []
        };
    }

    private static IReadOnlyList<IReadOnlyList<CardModel>> PredictNondescriptGuilty(Trial trial)
    {
        var player = trial.Owner!;
        return CardRewardPrediction.PredictCustom(
            player,
            (context, copy) =>
            {
                List<Reward> rewards = [];
                for (var i = 0; i < 2; i++)
                {
                    var options = CardCreationOptions.ForNonCombatWithDefaultOdds([copy.Character.CardPool]);
                    rewards.Add(CardRewardMirrors.Create(context, options, 3, copy));
                }

                return RewardsCmdMirrors.OfferCustom(context, copy, rewards);
            },
            () => OutOfCombatPredictionUtils.PredictCardRewardBundles(
                player,
                2,
                3,
                () => CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool])));
    }

    private static IReadOnlyList<IReadOnlyList<CardModel>> PredictNondescriptInnocent(Trial trial)
    {
        var player = trial.Owner!;
        // The real event adds Doubt to the deck before opening the transform selector.
        var addedCurse = CardPreviewUtils.CreateCard(ModelDb.Card<Doubt>(), player);
        return OutOfCombatPredictionUtils.PredictDistinctDeckTransformResultBundles(
            player,
            trial.Rng,
            transformCount: 2,
            extraTransformableCards: [addedCurse]);
    }
}
