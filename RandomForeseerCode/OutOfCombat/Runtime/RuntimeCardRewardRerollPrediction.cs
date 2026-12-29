using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;
using static RandomForeseer.OutOfCombat.CardRewardRerollPrediction;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeCardRewardRerollPrediction
{
    public static IReadOnlyList<RerollResult> Predict(
        RunContext context,
        CardReward reward,
        IReadOnlyList<CardReward> others,
        int previewCount)
    {
        var target = Offer.Capture(context, reward);

        // Only interchangeable offers can stand in for the target at later positions.
        // In particular, Prayer Wheel's extra reward lacks the combat reward's IsFromCombat flag.
        var groups = GroupRewards([reward, .. others]);
        if (groups.Count == 1)
        {
            List<RerollResult> sequence = [target.Reroll(context)];
            foreach (var other in others.Take(previewCount - 1))
            {
                sequence.Add(Offer.Capture(context, other).Reroll(context));
            }

            return sequence;
        }

        // Reserve the current reward for the preview, even when some siblings match it.
        groups[0].RemoveAt(0);
        if (groups[0].Count == 0)
        {
            groups.RemoveAt(0);
        }

        var remaining = groups.ConvertAll(group => new Queue<Offer>(group
            .Take(previewCount - 1)
            .Select(source => Offer.Capture(context, source))));
        return PredictOrders(new Branch(context, target, remaining), previewCount);
    }

    private static IReadOnlyList<RerollResult> PredictOrders(Branch root, int previewCount)
    {
        List<Branch> branches = [root];
        List<RerollResult> results = [];
        var generations = 1;
        try
        {
            // Each row previews the target after every distinct prefix of other rerolls.
            // Never show a row if the budget cannot cover all orders at that depth.
            while (true)
            {
                generations += 2 * branches.Sum(branch => branch.GroupCount);
                var last = results.Count + 1 == previewCount || generations > MaxRewardGenerations;
                var agreed = branches[0].Preview(last);
                for (var i = 1; i < branches.Count; i++)
                {
                    var result = branches[i].Preview(last);
                    if (!RunPredictionComparison.AreEqual(agreed.Cards, result.Cards))
                    {
                        return results;
                    }
                }

                results.Add(agreed);
                if (last)
                {
                    return results;
                }

                ExpandBranches(branches);
            }
        }
        finally
        {
            // The caller owns the initial context.
            for (var i = 1; i < branches.Count; i++)
            {
                branches[i].Context.Dispose();
            }
        }
    }

    private static void ExpandBranches(List<Branch> branches)
    {
        // Only expand branches present at the start of this depth.
        var count = branches.Count;
        for (var i = 0; i < count; i++)
        {
            var branch = branches[i];
            for (var j = 0; j < branch.GroupCount - 1; j++)
            {
                var sibling = branch.Fork();
                branches.Add(sibling);
                sibling.Advance(j);
            }

            // Reuse the parent for the last group once all siblings have forked.
            branch.Advance(branch.GroupCount - 1);
        }
    }

    private sealed class Branch(RunContext context, Offer target, List<Queue<Offer>> groups)
    {
        public RunContext Context => context;
        public int GroupCount => groups.Count;

        public RerollResult Preview(bool last)
        {
            if (last)
            {
                return target.Reroll(context);
            }

            using var preview = context.Fork();
            return target.CopyTo(preview).Reroll(preview);
        }

        public Branch Fork()
        {
            var fork = context.Fork();
            return new Branch(
                fork,
                target.CopyTo(fork),
                groups.ConvertAll(group => new Queue<Offer>(group.Select(offer => offer.CopyTo(fork)))));
        }

        public void Advance(int index)
        {
            var group = groups[index];
            group.Dequeue().Reroll(context);
            if (group.Count == 0)
            {
                groups.RemoveAt(index);
            }
        }
    }

    private readonly record struct Offer(CardReward Reward, Action? AfterGenerated)
    {
        public static Offer Capture(RunContext context, CardReward source) =>
            new(context.CopyCardReward(source), CardRewardAfterGenerated.Get(source));

        public Offer CopyTo(RunContext branch) => this with { Reward = branch.CopyCardReward(Reward) };

        public RerollResult Reroll(RunContext context)
        {
            // Event subscriptions are stripped at every copy. Reproduce supported effects
            // on the new cards without ever invoking a closure bound to a different run.
            CardRewardMirrors.Reroll(context, Reward);
            foreach (var handler in Delegate.EnumerateInvocationList(AfterGenerated))
            {
                if (CardRewardAfterGenerated.IsUpgrade(handler))
                {
                    RewardPagePreview.UpgradeCardsInReward(context, Reward);
                }
            }

            return new RerollResult([.. Reward.Cards]);
        }
    }
}
