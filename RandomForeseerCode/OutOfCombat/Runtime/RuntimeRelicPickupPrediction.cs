using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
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
                RelicCmdMirrors.Obtain(context, context.CopyRelicForPickup(relic), context.GetClone(player));
                return RunPredictionProjector.Project(context.History);
            },
            out tips,
            canPredict: () => AfterObtainedMirrors.IsRegistered(relic));
    }
}
