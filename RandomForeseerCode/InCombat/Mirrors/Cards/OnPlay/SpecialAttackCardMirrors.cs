using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class SpecialAttackCardMirrors
{
    public static void BoneShardsOnPlay(BoneShards card, CardOnPlayMirrorContext context)
    {
        if (card.Owner.Osty is not { } osty || !context.State.GetCreature(osty).IsAlive)
        {
            return;
        }

        DamageCmd.Attack(card.DynamicVars.OstyDamage.BaseValue)
            .FromOsty(osty, card, context.CardPlay)
            .TargetingAllOpponents(context.CombatState)
            .Simulate(context.Simulator);

        context.GainBlock(card.Owner.Creature);
        if (context.State.GetCreature(osty).IsAlive)
        {
            context.Simulator.Kill(osty, cardSource: context.Card);
        }
    }

    public static void ClawOnPlay(Claw card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var increase = card.DynamicVars["Increase"].BaseValue;
        foreach (var claw in context.OwnerState.AllCards.Where(predicted => predicted.Preview is Claw))
        {
            var preview = (Claw)claw.MutablePreview;
            preview.BuffFromClawPlay(increase);
        }
    }

    public static void EchoingSlashOnPlay(EchoingSlash card, CardOnPlayMirrorContext context)
    {
        using var attackContext = context.Simulator.CreateAttackContext(context.CardPlay);

        for (var hitCount = 1; hitCount > 0; hitCount--)
        {
            var results = context.Simulator.Damage(
                context.State.HittableEnemies,
                card.DynamicVars.Damage,
                card.Owner.Creature,
                context.Card,
                context.CardPlay);
            attackContext.AddHit(results);

            hitCount += results.Count(result => result.WasTargetKilled);
        }
    }

    public static void GoldAxeOnPlay(GoldAxe card, CardOnPlayMirrorContext context)
    {
        var finishedPlays = CombatManager.Instance.History.CardPlaysFinished.Count();
        finishedPlays += context.History.OfType<CombatPredictionCardPlayFinishedEntry>().Count();
        var damage = card.DynamicVars.CalculationBase.BaseValue +
                     card.DynamicVars.ExtraDamage.BaseValue * finishedPlays;

        DamageCmd.Attack(damage)
            .FromCard(card, context.CardPlay)
            .Targeting(context.Target)
            .Simulate(context.Simulator);
    }

    public static void MementoMoriOnPlay(MementoMori card, CardOnPlayMirrorContext context)
    {
        var target = context.State.HittableEnemies.MinBy(creature => context.State.GetCreature(creature).CurrentHp);
        if (target is null)
        {
            return;
        }

        DamageCmd.Attack(card.DynamicVars.Damage.IntValue)
            .FromCard(card, context.CardPlay)
            .Targeting(target)
            .Simulate(context.Simulator);
    }

    public static void OmnisliceOnPlay(Omnislice card, CardOnPlayMirrorContext context)
    {
        using var attackContext = context.Simulator.CreateAttackContext(context.CardPlay);

        var initialResults = context.Simulator.Damage(
            [context.Target],
            card.DynamicVars.Damage.BaseValue,
            DamageProps.card,
            card.Owner.Creature,
            context.Card,
            context.CardPlay);
        attackContext.AddHit(initialResults);

        if (initialResults is not [var firstResult, ..])
        {
            return;
        }

        var targets = context.State.GetTeammatesOf(firstResult.Receiver)
            .Where(creature => creature != context.Target && context.State.GetCreature(creature).IsHittable)
            .ToArray();

        if (targets.Length == 0)
        {
            return;
        }

        attackContext.AddHit(context.Simulator.Damage(
            targets,
            firstResult.TotalDamage + firstResult.OverkillDamage,
            ValueProp.Move,
            card.Owner.Creature,
            context.Card,
            context.CardPlay,
            ModifyDamageHookType.Cap));
    }

    public static void PactsEndOnPlay(PactsEnd card, CardOnPlayMirrorContext context)
    {
        if (context.OwnerState.ExhaustPile.Cards.Count >= card.DynamicVars.Cards.IntValue)
        {
            context.AttackAllOpponents();
        }
    }

    public static void RampageOnPlay(Rampage card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var increase = card.DynamicVars["Increase"].BaseValue;
        card.DynamicVars.Damage.BaseValue += increase;
        card.ExtraDamageFromPlays += increase;
    }

    public static void SculptingStrikeOnPlay(SculptingStrike card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        if (context.Simulator.IsOverOrEnding || context.State.GetCreature(card.Owner.Creature).IsDead)
        {
            return;
        }

        var candidates = context.OwnerState.Hand.Cards
            .Where(candidate => !candidate.Preview.LocalKeywords.Contains(CardKeyword.Ethereal))
            .ToList();
        if (candidates.Count > card.DynamicVars.Cards.IntValue)
        {
            context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
            return;
        }

        foreach (var candidate in candidates)
        {
            candidate.MutablePreview.AddKeyword(CardKeyword.Ethereal);
        }
    }

    public static void TheBallOnPlay(TheBall card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var increase = card.DynamicVars["Increase"].BaseValue;
        card.DynamicVars.Damage.BaseValue += increase;
        card.ExtraDamageFromPlays += increase;
    }

    public static void TheScytheOnPlay(TheScythe card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        card.BuffFromPlay(card.DynamicVars["Increase"].IntValue);
    }

    public static void TimberOnPlay(Timber card, CardOnPlayMirrorContext context)
    {
        using var attackContext = context.Simulator.CreateAttackContext(context.CardPlay);
        var results = context.Simulator.Damage(
            [context.Target],
            card.DynamicVars.Damage.BaseValue,
            ValueProp.Move,
            card.Owner.Creature,
            context.Card,
            context.CardPlay);
        attackContext.AddHit(results);

        if (results.Any(result => result.WasTargetKilled))
        {
            attackContext.AddHit(context.Simulator.Damage(
                context.State.HittableEnemies,
                card.DynamicVars["OnKillDamage"].BaseValue,
                ValueProp.Move,
                card.Owner.Creature,
                context.Card,
                context.CardPlay));
        }
    }

    public static void WahBlastOnPlay(WahBlast card, CardOnPlayMirrorContext context)
    {
        var hitsTwice = MelodyMirrors.HasMelody(context.Simulator, card.Owner, CardTag.Cho) ||
                        MelodyMirrors.HasMelody(context.Simulator, card.Owner, CardTag.Ki);
        context.AttackAllOpponents(hitsTwice ? 2 : 1);
    }

    public static void WahSymphonyOnPlay(WahSymphony card, CardOnPlayMirrorContext context)
    {
        var melodyCards = context.OwnerState.AllCards.Count(candidate =>
            candidate.Preview.Tags.Contains(CardTag.Cho) || candidate.Preview.Tags.Contains(CardTag.Ki));
        var amount = card.DynamicVars.CalculationBase.BaseValue + card.DynamicVars.ExtraDamage.BaseValue * melodyCards;

        DamageCmd.Attack(amount)
            .FromCard(card, context.CardPlay)
            .TargetingAllOpponents(context.CombatState)
            .Simulate(context.Simulator);
    }

    public static void WhistleOnPlay(Whistle card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.Simulator.Stun(context.Target);
    }
}
