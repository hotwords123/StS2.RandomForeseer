using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeRelicPickupPrediction
{
    public static bool TryPredict(
        Player player,
        RelicModel relic,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        // These effects matter to subsequent pickups but have no standalone prediction.
        if (relic is CursedPearl or DowsingRod or NeowsSacrifice or NeowsTalisman or NeowsTorment or
            Pomander or PrecariousShears or PreciseScissors)
        {
            tips = [];
            return true;
        }

        return RunPrediction.TryWithRuntime<IReadOnlyList<IHoverTip>>(
            player.RunState,
            "relic_pickup_prediction",
            relic.Id.Entry,
            context =>
            {
                var copy = context.CopyRelicForPickup(relic);
                if (RewardPagePredictionContext.HasOtherPendingReward(relic))
                {
                    context.RelicWithOtherPendingReward = copy;
                }

                RelicCmdMirrors.Obtain(context, copy, context.GetClone(player));
                if (copy is SilkenTress tress)
                {
                    return PredictSilkenTressReward(context, tress);
                }

                // The hovered relic already has a tip. Keep the full chain of pickup effects.
                var effects = context.History.Where(entry =>
                    entry.Event is not RelicObtained obtained || obtained.Relic != copy);
                return RunPredictionProjector.Project(effects);
            },
            out tips,
            canPredict: () => relic is SilkenTress || AfterObtainedMirrors.IsRegistered(relic));
    }

    private static IReadOnlyList<IHoverTip> PredictSilkenTressReward(RunContext context, SilkenTress relic)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInAllModes))
        {
            return [];
        }

        if (context.RelicWithOtherPendingReward == relic)
        {
            return [PredictionHoverTipFactory.Text("silken_tress_reward_offset")];
        }

        // AfterObtained only loses gold, which doesn't affect this roll. Simulate the next reward
        // here so a nested pickup never spends the relic's charge or draws future rewards.
        var start = context.History.Count;
        var reward = RewardsSetMirrors.GenerateMonsterCardReward(context, relic.Owner);
        context.Record(new CardRewardOffered([.. reward.Cards]));
        return RunPredictionProjector.Project(context.History.Skip(start));
    }
}
