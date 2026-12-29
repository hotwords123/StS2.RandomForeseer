using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Mirrors <see cref="NeowsBones.AfterObtained"/> before the draw or from the open reward page.</summary>
internal static class RuntimeNeowsBonesPrediction
{
    /// <summary>Only a pair of offers has an alternative pickup order.</summary>
    internal abstract record Result
    {
        private Result()
        {
        }

        internal sealed record OffersOnly(
            NeowsBones Bones,
            IReadOnlyList<RunPredictionHistoryEntry> History) : Result;

        internal sealed record BothOrders(Outcome Forward, Outcome Reverse) : Result;
    }

    internal sealed record Outcome(
        IReadOnlyList<RunPredictionHistoryEntry> History,
        RelicModel First,
        RelicModel Second);

    /// <summary>Draw the offers once, then simulate both pickup orders from the generated reward page.</summary>
    public static Result Simulate(RunContext context, Player player, NeowsBones bones)
    {
        var (forwardBones, offers) = Draw(context, player, bones);
        if (offers is not [var first, var second])
        {
            return new Result.OffersOnly(forwardBones, context.RunHistory);
        }

        using var reverse = context.Fork();
        var reverseBones = reverse.GetClone(forwardBones);

        // Unclaimed offers are outside the run graph. Copy both before the forward pickups assign owners.
        var reverseFirst = reverse.CopyRelicForPickup(second);
        var reverseSecond = reverse.CopyRelicForPickup(first);

        var saveAfterEvent = RuntimeRelicPickupPrediction.SavesAfterAncientEvent;
        var forward = SimulateOrder(context, forwardBones, first, second, saveAfterEvent);
        var backward = SimulateOrder(reverse, reverseBones, reverseFirst, reverseSecond, saveAfterEvent);
        return new Result.BothOrders(forward, backward);
    }

    private static (NeowsBones Bones, RelicModel[] Offers) Draw(RunContext context, Player player, NeowsBones source)
    {
        var owner = context.GetClone(player);
        var bones = (NeowsBones)RelicCmdMirrors.Obtain(context, context.CopyRelicForPickup(source), owner);

        // AllPossibleOptions creates fresh mutable offers. Preset relic rewards need no further rolls.
        var pool = NeowsBones.GetValidRelics(owner).ToList();
        pool.UnstableShuffle(owner.PlayerRng.NonCombatGeneration);
        var offers = pool.Take(bones.DynamicVars["Relics"].IntValue).ToArray();
        RewardsCmdMirrors.OfferCustom(context, owner, [.. offers.Select(r => RelicRewardMirrors.Create(r, owner))]);
        return (bones, offers);
    }

    /// <summary>Resolve two unclaimed mutable offers using the bones already obtained in this branch.</summary>
    public static Outcome SimulateOrder(
        RunContext context,
        NeowsBones bones,
        RelicModel first,
        RelicModel second,
        bool saveAfterEvent)
    {
        RelicCmdMirrors.Obtain(context, first, bones.Owner);
        context.Record(new PlayerDecisionPoint()); // Return to the other unclaimed reward.
        SimulateLastReward(context, bones, second, saveAfterEvent);
        return new Outcome(context.RunHistory, first, second);
    }

    /// <summary>Take the final offer and finish the event using the state after the first pickup.</summary>
    public static void SimulateLastReward(
        RunContext context,
        NeowsBones bones,
        RelicModel last,
        bool saveAfterEvent)
    {
        var player = bones.Owner;
        RelicCmdMirrors.Obtain(context, last, player);

        using (context.BeginAction(bones, PredictionActionKind.RelicEffect))
        {
            RandomCurses.AddToDeck(context, player, bones.DynamicVars["Curses"].IntValue);
        }

        if (saveAfterEvent)
        {
            context.Record(new RunSavePoint());
        }
        else
        {
            // In multiplayer the player can inspect the curses while waiting for the other players.
            context.Record(new PlayerDecisionPoint());
        }

        // Silken Tress may already have been claimed on the live page or spent on a custom reward.
        if (player.GetRelic<SilkenTress>() is { IsUsedUp: false } tress)
        {
            RuntimeRelicPickupPrediction.PredictNextCombatReward(context, tress);
        }
    }
}
