using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Runtime;

namespace RandomForeseer.OutOfCombat;

internal static class CardRewardRerollPrediction
{
    // Allow three preview positions even with six distinct offers (51 generations).
    // Both backends stop before any position they cannot check in full.
    internal const int MaxRewardGenerations = 64;

    public static IReadOnlyList<IHoverTip> GetHoverTips(CardReward reward)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.DriftwoodRerollPredictionEnabled || !reward.CanReroll)
        {
            return [];
        }

        var otherRewards = RewardPagePredictionContext.GetPendingRerollRewards(reward)
            .Where(other => other != reward)
            .ToArray();
        var previewCount = Math.Min(settings.DriftwoodRerollPreviewCount, otherRewards.Length + 1);
        if (!RunPrediction.TryWithRuntime(
                reward.Player.RunState,
                "card_reward_reroll_prediction",
                "predict_with_runtime",
                context => RuntimeCardRewardRerollPrediction.Predict(context, reward, otherRewards, previewCount),
                out var results))
        {
            results = PredictSequence(reward, otherRewards, previewCount);
        }

        if (results is [var singleResult])
        {
            return [.. singleResult.Cards.ToPredictionHoverTips()];
        }

        return
        [
            PredictionHoverTipFactory.Text("driftwood_reroll_sequence"),
            .. results.Select((result, index) =>
                PredictionHoverTipFactory.CardBundle(result.Cards, isDimmed: index > 0))
        ];
    }

    private static IReadOnlyList<RerollResult> PredictSequence(
        CardReward reward,
        IReadOnlyList<CardReward> otherRewards,
        int previewCount)
    {
        List<RerollResult> results = [];
        var groups = GroupRewards(otherRewards).ConvertAll(group => new RerollGroup(group[0], group.Count));
        List<RerollBranch> branches = [new(new RunPredictionContext(reward.Player), groups)];
        var depth = 0;
        var steps = 1;

        while (branches.Count > 0)
        {
            IReadOnlyList<CardModel>? agreedCards = null;
            foreach (var branch in branches)
            {
                var cards = PredictReward(branch.Context.Clone(), reward);

                if (agreedCards == null)
                {
                    agreedCards = cards;
                }
                else if (!agreedCards.Select(card => card.Id).SequenceEqual(cards.Select(card => card.Id)))
                {
                    // If any branch does not produce the same cards, return the results so far.
                    return results;
                }
            }

            results.Add(new RerollResult(agreedCards!));
            if (depth + 1 == previewCount)
            {
                break;
            }

            // Each new branch generates the other reward, then previews the current reward on a copy.
            steps += branches.Sum(branch => branch.RemainingGroups.Count) * 2;
            if (steps > MaxRewardGenerations)
            {
                break;
            }

            List<RerollBranch> nextBranches = [];
            foreach (var branch in branches)
            {
                foreach (var nextGroup in branch.RemainingGroups)
                {
                    var nextContext = branch.Context.Clone();
                    _ = PredictReward(nextContext, nextGroup.Reward);

                    nextBranches.Add(new RerollBranch(nextContext,
                    [
                        .. branch.RemainingGroups
                            .Select(group => group.Reward == nextGroup.Reward
                                ? group with { Count = group.Count - 1 }
                                : group)
                            .Where(group => group.Count > 0)
                    ]));
                }
            }

            branches = nextBranches;
            depth++;
        }

        return results;
    }

    internal static List<List<CardReward>> GroupRewards(IReadOnlyList<CardReward> rewards)
    {
        // Assume in-place hook changes to RerollOptions have the same effect whether
        // equivalent rewards share an options instance or use separate instances.
        List<List<CardReward>> groups = [];
        foreach (var reward in rewards)
        {
            var group = groups.Find(group => AreRerollEquivalent(group[0], reward));
            if (group == null)
            {
                groups.Add([reward]);
            }
            else
            {
                group.Add(reward);
            }
        }

        return groups;
    }

    private static bool AreRerollEquivalent(CardReward first, CardReward second)
    {
        var firstOptions = first.RerollOptions;
        var secondOptions = second.RerollOptions;

        // Preserve pool order and filter identity: creation hooks may expand or replace the original pools.
        return first.Player == second.Player &&
               first.OptionCount == second.OptionCount &&
               firstOptions.Source == secondOptions.Source &&
               firstOptions.RarityOdds == secondOptions.RarityOdds &&
               firstOptions.Flags == secondOptions.Flags &&
               ReferenceEquals(firstOptions.RngOverride, secondOptions.RngOverride) &&
               firstOptions.CardPools.SequenceEqual(secondOptions.CardPools) &&
               firstOptions.CardPoolFilter == secondOptions.CardPoolFilter &&
               CardRewardAfterGenerated.Get(first) == CardRewardAfterGenerated.Get(second);
    }

    private static IReadOnlyList<CardModel> PredictReward(RunPredictionContext context, CardReward reward)
    {
        return CardRewardPrediction.PredictCards(
            context,
            reward.OptionCount,
            CardRewardPrediction.CloneOptions(reward.RerollOptions, context.GetOrCloneRng),
            CardRewardAfterGenerated.Get(reward));
    }

    internal readonly record struct RerollResult(IReadOnlyList<CardModel> Cards);

    private readonly record struct RerollGroup(CardReward Reward, int Count);

    private readonly record struct RerollBranch(
        RunPredictionContext Context,
        IReadOnlyList<RerollGroup> RemainingGroups);
}
