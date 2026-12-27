using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.OutOfCombat;

/// <summary>Queries pending rewards across a player's active pages or on a specific card reward's page.</summary>
internal static class RewardPagePredictionContext
{
    private static readonly ConditionalWeakTable<CardReward, RewardsSet> CardRewardSets = [];
    private static readonly ConditionalWeakTable<RewardsSet, NeowsBones> BonesSources = [];

    public static void Register(RewardsSet rewardsSet)
    {
        // Hover callbacks run outside the action that opened the page. Nested pickups have their own source.
        if (PredictionSourceContext.CurrentSource is PredictionSource.Relic { Model: NeowsBones bones } &&
            bones.Owner == rewardsSet.Player)
        {
            BonesSources.AddOrUpdate(rewardsSet, bones);
        }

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
        // Reward.SelectUnsynchronized sets SuccessfullySelected only after OnSelect returns.
        // The current choice and each claim awaiting a child page still count as pending on their own pages.
        return GetRewardStack(player).Any(state => state.set.Rewards.Count(reward => !reward.SuccessfullySelected) > 1);
    }

    /// <summary>Resolves the source and sibling reward for an unclaimed relic on a mandatory two-relic page.</summary>
    public static (NeowsBones Bones, RelicReward Other)? GetNeowsBonesReward(Player player, RelicModel hovered)
    {
        var page = GetRewardStack(player).LastOrDefault()?.set;
        if (page == null || !BonesSources.TryGetValue(page, out var bones) ||
            page is not { DisallowSkipping: true, Rewards: [RelicReward first, RelicReward second] })
        {
            return null;
        }

        if (first.Relic == hovered && !first.SuccessfullySelected)
        {
            return (bones, second);
        }

        if (second.Relic == hovered && !second.SuccessfullySelected)
        {
            return (bones, first);
        }

        return null;
    }

    private static IReadOnlyList<RewardsSetSynchronizer.RewardsSetState> GetRewardStack(Player player)
    {
        // During reload the hovered control, run and reward synchronizer can belong to different sessions.
        var manager = RunManager.Instance;
        var synchronizer = manager.RewardsSetSynchronizer;
        if (player.RunState != manager.State || synchronizer?._playerCollection != manager.State)
        {
            return [];
        }

        return synchronizer.GetRewardStateForPlayer(player).rewardsStack;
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
