using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class MultiHitAttackCardMirrors
{
    public static void MadScienceViolenceOnPlay(MadScience card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars[MadScience.violenceHitsKey].IntValue);
    }

    public static void DismantleOnPlay(Dismantle card, CardOnPlayMirrorContext context)
    {
        var hitCount = context.State.HasPower<VulnerablePower>(context.Target)
            ? card.DynamicVars.HitCount.IntValue
            : 1;
        context.AttackSingle(hitCount);
    }

    public static void FiendFireOnPlay(FiendFire card, CardOnPlayMirrorContext context)
    {
        var cardsToExhaust = context.OwnerState.Hand.Cards.ToArray();
        foreach (var cardToExhaust in cardsToExhaust)
        {
            context.Simulator.Exhaust(cardToExhaust);
        }

        context.AttackSingle(cardsToExhaust.Length);
    }

    public static void GunkUpOnPlay(GunkUp card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars.HitCount.IntValue);
        context.Simulator.CreateAndAddGeneratedCardsToCombat<Slimed>(
            card.Owner,
            PileType.Discard,
            count: 1,
            creator: card.Owner);
    }

    public static void HeavenlyDrillOnPlay(HeavenlyDrill card, CardOnPlayMirrorContext context)
    {
        var hitCount = context.ResolveEnergyXValue();
        if (hitCount >= card.DynamicVars.Energy.IntValue)
        {
            hitCount *= 2;
        }

        context.AttackSingle(hitCount);
    }

    public static void MaulOnPlay(Maul card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars.HitCount.IntValue);

        var increase = card.DynamicVars["Increase"].BaseValue;
        foreach (var maul in context.OwnerState.AllCards.Where(predicted => predicted.Preview is Maul))
        {
            var preview = (Maul)maul.MutablePreview;
            preview.BuffFromMaulPlay(increase);
        }
    }

    public static void SovereignBladeOnPlay(SovereignBlade card, CardOnPlayMirrorContext context)
    {
        var hitCount = card.DynamicVars.HitCount.IntValue;
        if (card.TargetType == TargetType.AllEnemies)
        {
            context.AttackAllOpponents(hitCount);
        }
        else
        {
            context.AttackSingle(hitCount);
        }

        if (context.State.GetPowerAmount<ParryPower>(card.Owner.Creature) > 0)
        {
            var block = card.DynamicVars.CalculatedBlock;
            context.GainBlock(card.Owner.Creature, context.Calculate(block), block.Props);
        }
    }

    public static void SpiteOnPlay(Spite card, CardOnPlayMirrorContext context)
    {
        var lostHpThisTurn = CombatManager.Instance.History.Entries
            .OfType<DamageReceivedEntry>()
            .Any(entry =>
                entry.HappenedThisTurn(context.CombatState) &&
                entry.Receiver == card.Owner.Creature &&
                entry.Result.UnblockedDamage > 0);
        lostHpThisTurn = lostHpThisTurn || context.History
            .OfType<CombatPredictionDamageReceivedEntry>()
            .Any(entry =>
                entry.Receiver == card.Owner.Creature &&
                entry.Result.UnblockedDamage > 0);

        context.AttackSingle(lostHpThisTurn ? card.DynamicVars.HitCount.IntValue : 1);
    }
}
