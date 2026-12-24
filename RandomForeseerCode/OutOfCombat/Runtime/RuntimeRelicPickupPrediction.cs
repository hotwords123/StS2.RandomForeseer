using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;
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

        return RunPrediction.TryWithRuntime(
            player.RunState,
            "relic_pickup_prediction",
            relic.Id.Entry,
            context => Predict(context, player, relic),
            out tips,
            canPredict: () => relic is NeowsBones or SilkenTress || AfterObtainedMirrors.IsRegistered(relic));
    }

    private static IReadOnlyList<IHoverTip> Predict(RunContext context, Player player, RelicModel relic)
    {
        var fairModeEnabled = ModData.Settings.FairModeEnabled;
        if (relic is NeowsBones bones)
        {
            var result = RuntimeNeowsBonesPrediction.Simulate(context, player, bones);
            return NeowsBonesProjector.Project(result, fairModeEnabled);
        }

        var copy = context.CopyRelicForPickup(relic);
        RelicCmdMirrors.Obtain(context, copy, context.GetClone(player));

        var returnsToRewards = RewardPagePredictionContext.HasOtherPendingReward(relic);
        if (returnsToRewards)
        {
            context.Record(new PlayerDecisionPoint());
        }
        else if (player.RunState.CurrentRoom is EventRoom { CanonicalEvent: AncientEventModel, IsPreFinished: false } &&
                 SavesAfterAncientEvent)
        {
            context.Record(new RunSavePoint());
        }

        if (copy is SilkenTress tress)
        {
            if (returnsToRewards)
            {
                return fairModeEnabled
                    ? []
                    : [PredictionHoverTipFactory.Text("silken_tress_reward_offset")];
            }

            PredictNextCombatReward(context, tress);
        }

        return RunPredictionProjector.Project(
            RunPredictionProjector.GetVisibleHistory(context.History, fairModeEnabled),
            rootRelic: copy);
    }

    /// <summary>See <see cref="EventRoom.OnEventStateChanged"/> after the entire ancient option resolves.</summary>
    /// <remarks>In multiplayer assume another player can wait to finish the event.</remarks>
    internal static bool SavesAfterAncientEvent =>
        RunManager.Instance.GetCurrentNetGameType() == NetGameType.Singleplayer;

    internal static void PredictNextCombatReward(RunContext context, SilkenTress tress)
    {
        // Entering the next room saves in every mode. Silken Tress only loses gold on pickup.
        context.Record(new RunSavePoint());
        using var action = context.BeginAction(tress, PredictionActionKind.RelicEffect);
        var reward = RewardsSetMirrors.GenerateMonsterCardReward(context, tress.Owner);
        context.Record(new CardRewardOffered([.. reward.Cards]));
        context.Record(new PlayerDecisionPoint());
    }
}
