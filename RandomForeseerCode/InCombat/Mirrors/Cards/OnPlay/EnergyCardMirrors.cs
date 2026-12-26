using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class EnergyCardMirrors
{
    public static void BelieveInYouOnPlay(BelieveInYou card, CardOnPlayMirrorContext context)
    {
        context.Simulator.GainEnergy(context.TargetPlayer, card.DynamicVars.Energy.IntValue);
    }

    public static void DoubleEnergyOnPlay(DoubleEnergy card, CardOnPlayMirrorContext context)
    {
        context.Simulator.GainEnergy(card.Owner, context.OwnerState.Energy);
    }

    public static void EnergySurgeOnPlay(EnergySurge card, CardOnPlayMirrorContext context)
    {
        foreach (var ally in context.State.GetTeammatesOf(card.Owner.Creature))
        {
            if (ally.IsPlayer && context.State.GetCreature(ally).IsAlive)
            {
                context.Simulator.GainEnergy(ally.Player!, card.DynamicVars.Energy.IntValue);
            }
        }
    }

    public static void ForgottenRitualOnPlay(ForgottenRitual card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner.Creature;
        if (context.History.LiveEntriesThisTurn<CardExhaustedEntry>().Any(entry => entry.Actor == owner) ||
            context.History.EntriesThisTurn<CombatPredictionCardExhaustedEntry>().Any(entry => entry.Actor == owner))
        {
            context.Simulator.GainEnergy(card.Owner, card.DynamicVars.Energy.IntValue);
        }
    }

    public static void SunderOnPlay(Sunder card, CardOnPlayMirrorContext context)
    {
        var attack = context.AttackSingle();
        if (attack.Results.Any(hit => hit.Any(result => result.WasTargetKilled)))
        {
            context.Simulator.GainEnergy(card.Owner, card.DynamicVars.Energy.IntValue);
        }
    }
}
