using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RewardsSet"/> for custom rewards.</summary>
internal static class RewardsSetMirrors
{
    private delegate void PopulateReward(Reward reward, RunContext context);

    private static readonly MethodMirrorRegistry<PopulateReward> Populate = MirrorRegistry.Define<PopulateReward>(
        typeof(Reward).GetMethod(nameof(Reward.Populate))!,
        static (_, _) => { });

    static RewardsSetMirrors()
    {
        Populate.Register<CardReward>(CardRewardMirrors.Populate);
        Populate.Register<PotionReward>(PotionRewardMirrors.Populate);
        Populate.Register<RelicReward>(RelicRewardMirrors.Populate);
    }

    /// <summary>Mirrors <see cref="RewardsSet.GenerateWithoutOffering"/>.</summary>
    public static void GenerateWithoutOffering(RunContext context, RewardsSet set)
    {
        if (set._isGenerated)
        {
            return;
        }

        if (set.Room != null)
        {
            throw context.Unsupported("Expected a custom reward page on the predicted run.");
        }

        context.RequirePredictionPlayer(set.Player);

        foreach (var reward in set.Rewards)
        {
            Populate.GetInvoker(reward)(reward, context);
        }

        // Omit ModifyRewards, population of added rewards and AfterModifyingRewards.
        // Without a room, vanilla page hooks only affect gold and reroll availability.
        // Neither changes the initial card, potion or relic offers or their RNG progress.
        set.Rewards.Sort((x, y) => x.RewardsSetIndex.CompareTo(y.RewardsSetIndex));
        set._isGenerated = true;
    }
}
