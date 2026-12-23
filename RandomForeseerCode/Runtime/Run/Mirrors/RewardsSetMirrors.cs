using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RewardsSet"/> for reward generation.</summary>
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

    /// <summary>See <see cref="RewardsSet.GenerateRewardsFor"/> and <see cref="RewardsSet.GenerateWithoutOffering"/>.</summary>
    /// <remarks>Assumes a normal monster fight with gold. Stops at the initial card offer, before page hooks.</remarks>
    public static CardReward GenerateMonsterCardReward(RunContext context, Player player)
    {
        context.RequirePredictionPlayer(player);

        var potion = PotionRewardOddsMirrors.Roll(context, player, RoomType.Monster)
            ? PotionRewardMirrors.Create(player)
            : null;
        var options = CardCreationOptions.ForRoom(player, RoomType.Monster).WithFlags(CardCreationFlags.IsFromCombat);
        var cards = CardRewardMirrors.Create(context, options, 3, player);

        // The encounter determines the gold range. Only its single draw matters for the card offer.
        _ = player.PlayerRng.Rewards.NextInt(1);
        if (potion != null)
        {
            PotionRewardMirrors.Populate(potion, context);
        }

        CardRewardMirrors.Populate(cards, context);
        return cards;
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
