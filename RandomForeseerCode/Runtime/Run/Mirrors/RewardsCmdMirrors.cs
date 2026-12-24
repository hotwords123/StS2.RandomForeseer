using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.ObjectGraph;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RewardsCmd"/> through reward generation.</summary>
internal static class RewardsCmdMirrors
{
    /// <summary>Mirrors <see cref="RewardsCmd.OfferCustom"/>.</summary>
    /// <remarks>Supply prediction-owned rewards. Returns the displayed order before any player choices.</remarks>
    public static List<Reward> OfferCustom(RunContext context, Player player, List<Reward> rewards)
    {
        context.RequirePredictionPlayer(player);
        if (rewards.Any(reward => reward.Player != player))
        {
            throw context.Unsupported("Custom rewards must belong to the prediction player.");
        }

        if (player.Creature.IsDead)
        {
            return [];
        }

        var set = new RewardsSet(player).WithCustomRewards(rewards);
        RewardsSetMirrors.GenerateWithoutOffering(context, set);

        // The page determines final display order after all generation callbacks have run.
        foreach (var reward in set.Rewards)
        {
            switch (reward)
            {
                case CardReward cards:
                    context.Record(new CardRewardOffered([.. cards.Cards]));
                    break;

                case PotionReward { Potion: { } potion }:
                    context.Record(new PotionRewardOffered(potion));
                    break;

                case RelicReward { Relic: { } relic }:
                    context.Record(new RelicRewardOffered(relic, ModelSnapshotCopier.Copy(relic)));
                    break;
            }
        }

        if (set.Rewards.Count > 0)
        {
            context.Record(new PlayerDecisionPoint());
        }

        return set.Rewards;
    }
}
