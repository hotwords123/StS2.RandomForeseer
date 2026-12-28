using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Data;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimePaelsWingSacrificePrediction
{
    /// <summary>Predicts the relic granted by <see cref="PaelsWing.OnSacrifice"/> once the caller verifies the threshold.</summary>
    public static bool TryPredict(
        PaelsWing paelsWing,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        return RunPrediction.TryWithRuntime(
            paelsWing.Owner.RunState,
            "card_reward_alternative_prediction",
            PaelsWing.sacrificeAlternativeKey,
            context =>
            {
                // Neither the draw nor the pickup reads the updated sacrifice counter.
                var player = context.GetClone(paelsWing.Owner);
                var relic = RelicFactoryMirrors.PullNextRelicForRewardFromFront(context, player).ToMutable();
                RelicCmdMirrors.Obtain(context, relic, player);
                return new RunPredictionProjector(ModData.Settings).Project(context.RunHistory);
            },
            out tips);
    }
}
