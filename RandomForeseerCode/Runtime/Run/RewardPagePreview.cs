using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.Runtime.Run;

internal static class RewardPagePreview
{
    /// <summary>Generate the whole page, then assume the player takes its relics in display order.</summary>
    public static void OfferAndObtainRelics(RunContext context, Player player, List<Reward> rewards)
    {
        // Taking War Paint and Whetstone in reverse order can change both sets of upgrade targets.
        // TODO: When RunContext supports forking, branch after generation to preview each relic as the first pickup.
        var offers = RewardsCmdMirrors.OfferCustom(context, player, rewards);
        foreach (var reward in offers.OfType<RelicReward>())
        {
            if (reward.Relic is { } relic)
            {
                RelicCmdMirrors.Obtain(context, relic, player);
            }
        }
    }

    /// <summary>See <see cref="TheFutureOfPotions.Trade"/>.</summary>
    public static void UpgradeCardsInReward(RunContext context, CardReward reward)
    {
        foreach (var card in reward.Cards)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }
}
