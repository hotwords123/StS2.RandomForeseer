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

    /// <summary>Pickup ranges index the full history and include nested effects.</summary>
    internal sealed record Outcome(
        NeowsBones Bones,
        IReadOnlyList<RunPredictionHistoryEntry> History,
        Pickup First,
        Pickup Second);

    internal sealed record Pickup(RelicModel Relic, Range Range);

    /// <summary>Start with a fresh context and the original player and relic so both orders share the same starting state.</summary>
    public static Result Simulate(RunContext context, Player player, NeowsBones bones)
    {
        var (forwardBones, offers) = Draw(context, player, bones);
        if (offers.Length != 2)
        {
            return new Result.OffersOnly(forwardBones, context.RunHistory);
        }

        using var reverse = new RunContext(player.RunState);
        var (reverseBones, replay) = Draw(reverse, player, bones);
        if (!offers.Select(r => r.Id).SequenceEqual(replay.Select(r => r.Id)))
        {
            throw context.Unsupported("Neow's Bones offers changed while replaying the draw.");
        }

        var saveAfterEvent = RuntimeRelicPickupPrediction.SavesAfterAncientEvent;
        var forward = SimulateOrder(context, forwardBones, offers[0], offers[1], saveAfterEvent);
        var backward = SimulateOrder(reverse, reverseBones, replay[1], replay[0], saveAfterEvent);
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
        var firstPickup = Obtain(context, bones.Owner, first);
        context.Record(new PlayerDecisionPoint()); // Return to the other unclaimed reward.
        var secondPickup = SimulateLastReward(context, bones, second, saveAfterEvent);
        return new Outcome(bones, context.RunHistory, firstPickup, secondPickup);
    }

    /// <summary>Take the final offer and finish the event using the state after the first pickup.</summary>
    public static Pickup SimulateLastReward(
        RunContext context,
        NeowsBones bones,
        RelicModel last,
        bool saveAfterEvent)
    {
        var player = bones.Owner;
        var pickup = Obtain(context, player, last);

        using (context.BeginAction(bones, PredictionActionKind.RelicEffect))
        {
            AfterObtainedMirrors.AddRandomCurses(context, player, bones.DynamicVars["Curses"].IntValue);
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

        return pickup;
    }

    private static Pickup Obtain(RunContext context, Player player, RelicModel relic)
    {
        var start = context.RunHistory.Count;
        RelicCmdMirrors.Obtain(context, relic, player);
        return new Pickup(relic, start..context.RunHistory.Count);
    }
}
