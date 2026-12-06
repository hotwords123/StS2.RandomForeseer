using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

internal static class PaelsEyeMirrors
{
    public static bool ShouldTakeExtraTurnEarly(PaelsEye relic, ShouldTakeExtraTurnMirrorContext context)
    {
        return relic.Owner == context.Player && CanTrigger(relic, context.History);
    }

    public static void BeforeSideTurnEndEarly(PaelsEye relic, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(relic.Owner.Creature) && CanTrigger(relic, context.History))
        {
            context.Simulator.ExhaustHand(relic.Owner);
        }
    }

    private static bool CanTrigger(PaelsEye relic, CombatPredictionHistory history)
    {
        var owner = relic.Owner;
        if (relic.UsedThisCombat || !relic.WasOwnerPartOfLastPlayerTurn ||
            owner.PlayerCombatState?.TurnNumber == 1 && owner.Relics.Any(r => r is WhisperingEarring))
        {
            return false;
        }

        return history.CardPlaysFinishedThisTurn.All(cardPlay => cardPlay.Player != owner || cardPlay.IsAutoPlay);
    }
}
