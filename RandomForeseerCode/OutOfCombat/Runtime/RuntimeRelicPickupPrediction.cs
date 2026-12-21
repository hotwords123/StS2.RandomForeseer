using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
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

                // The hovered relic already has a tip. Keep the full chain of pickup effects.
                var effects = context.History.Where(entry =>
                    entry.Event is not RelicObtained obtained || obtained.Relic != copy);
                return RunPredictionProjector.Project(effects);
            },
            out tips,
            canPredict: () => AfterObtainedMirrors.IsRegistered(relic));
    }
}
