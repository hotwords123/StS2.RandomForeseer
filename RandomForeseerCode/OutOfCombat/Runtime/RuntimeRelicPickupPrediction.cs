using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;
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
        // Even a relic with no standalone prediction can change the other pickup or the final curse.
        if (RewardPagePredictionContext.GetNeowsBonesReward(player, relic) is { } reward)
        {
            return RunPrediction.TryWithRuntime(
                player.RunState,
                "relic_pickup_prediction",
                "neows_bones_reward",
                context => PredictNeowsBonesReward(context, reward.Bones, relic, reward.Other),
                out tips);
        }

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

    private static IReadOnlyList<IHoverTip> PredictNeowsBonesReward(
        RunContext context,
        NeowsBones bones,
        RelicModel hovered,
        RelicReward other)
    {
        // The live run already includes the draw and any completed pickup.
        var bonesCopy = context.GetClone(bones);
        var current = context.CopyRelicForPickup(hovered);
        var fairModeEnabled = ModData.Settings.FairModeEnabled;
        if (other.SuccessfullySelected)
        {
            RuntimeNeowsBonesPrediction.SimulateLastReward(context, bonesCopy, current, SavesAfterAncientEvent);
            return RunPredictionProjector.Project(context.RunHistory.GetVisibleHistory(fairModeEnabled), current);
        }

        var outcome = RuntimeNeowsBonesPrediction.SimulateOrder(
            context,
            bonesCopy,
            current,
            context.CopyRelicForPickup(other.Relic!),
            SavesAfterAncientEvent);
        return NeowsBonesProjector.Project(outcome, fairModeEnabled);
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

        var returnsToRewards = RewardPagePredictionContext.HasOtherPendingReward(player);
        if (returnsToRewards)
        {
            context.Record(new PlayerDecisionPoint());
        }
        else if (player.RunState.CurrentRoom is EventRoom { CanonicalEvent: AncientEventModel, IsPreFinished: false } &&
                 SavesAfterAncientEvent)
        {
            context.Record(new RunSavePoint());
        }

        // Neow's Bones is handled above. Other pending rewards could still spend the effect.
        if (copy is SilkenTress tress && !returnsToRewards)
        {
            PredictNextCombatReward(context, tress);
        }

        return RunPredictionProjector.Project(
            context.RunHistory.GetVisibleHistory(fairModeEnabled),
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
