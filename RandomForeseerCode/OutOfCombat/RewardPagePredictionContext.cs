using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.OutOfCombat;

/// <summary>Queries pending rewards across a player's active pages or on a specific card reward's page.</summary>
internal static class RewardPagePredictionContext
{
    private static readonly ConditionalWeakTable<CardReward, RewardsSet> CardRewardSets = [];

    public static void Register(RewardsSet rewardsSet)
    {
        foreach (var reward in FlattenRewards(rewardsSet.Rewards).OfType<CardReward>())
        {
            CardRewardSets.AddOrUpdate(reward, rewardsSet);
        }
    }

    /// <summary>
    /// Returns a current snapshot of the unclaimed, rerollable card rewards on the registered page,
    /// including <paramref name="reward"/> when eligible. Returns an empty list if no page is registered.
    /// </summary>
    public static IReadOnlyList<CardReward> GetPendingRerollRewards(CardReward reward)
    {
        if (!CardRewardSets.TryGetValue(reward, out var rewardsSet))
        {
            return [];
        }

        return
        [
            .. FlattenRewards(rewardsSet.Rewards)
                .OfType<CardReward>()
                .Where(other => !other.SuccessfullySelected && other.CanReroll)
        ];
    }

    /// <summary>Whether taking the current reward leaves another reward on any active page.</summary>
    public static bool HasOtherPendingReward(Player player)
    {
        var stack = RunManager.Instance.RewardsSetSynchronizer
            .GetRewardStateForPlayer(player).rewardsStack;

        // Reward.SelectUnsynchronized sets SuccessfullySelected only after OnSelect returns.
        // The current choice and each claim awaiting a child page still count as pending on their own pages.
        return stack.Any(state => state.set.Rewards.Count(reward => !reward.SuccessfullySelected) > 1);
    }

    private static IEnumerable<Reward> FlattenRewards(IEnumerable<Reward> rewards)
    {
        foreach (var reward in rewards)
        {
            yield return reward;
            if (reward is not LinkedRewardSet linkedReward)
            {
                continue;
            }

            foreach (var childReward in FlattenRewards(linkedReward.Rewards))
            {
                yield return childReward;
            }
        }
    }
}
