using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class ArrowCardMirrors
{
    public static void GeneralShotOnPlay(CardModel card, CardOnPlayMirrorContext context)
    {
        ShootArrowAtTarget(card, context);
    }

    public static void BlossomShotOnPlay(BlossomShot card, CardOnPlayMirrorContext context)
    {
        context.Simulator.ShootArrowAtTarget(context.Target, card.Owner, context.Card, () =>
        {
            var command = CreateArrowAttack(card, context).Simulate(context.Simulator);
            var amount = command.Results
                .SelectMany(hit => hit)
                .Sum(result => result.TotalDamage + result.OverkillDamage);
            context.ApplyPower<StretchPower>(card.Owner.Creature, amount);
        });
    }

    public static void BowSmackOnPlay(BowSmack card, CardOnPlayMirrorContext context)
    {
        var wasImpaled = context.Simulator.CreatureIsImpaledByArrow(context.Target);
        context.AttackSingle();

        if (wasImpaled)
        {
            context.Simulator.GainEnergy(card.Owner, card.DynamicVars.Energy.IntValue);
        }
    }

    public static void HobblingShotOnPlay(HobblingShot card, CardOnPlayMirrorContext context)
    {
        if (ShootArrowAtTarget(card, context))
        {
            context.ApplyPower<WeakPower>(context.Target, card.DynamicVars["Power"].BaseValue);
            context.ApplyPower<VulnerablePower>(context.Target, card.DynamicVars["Power"].BaseValue);
        }
    }

    public static void MelodicShotOnPlay(MelodicShot card, CardOnPlayMirrorContext context)
    {
        var hitCount = (int)context.Calculate(card.DynamicVars[MelodicShot._calculatedHitsKey]);
        ShootArrowAtTarget(card, context, hitCount);
    }

    public static void QuiverOnPlay(Quiver card, CardOnPlayMirrorContext context)
    {
        for (var i = 0; i < card.DynamicVars.Repeat.BaseValue; i++)
        {
            context.Simulator.GainArrowSlot(card.Owner);
        }
    }

    public static void RainShotOnPlay(RainShot card, CardOnPlayMirrorContext context)
    {
        var simulator = context.Simulator;
        if (context.State.GetCreature(context.Target).IsDead ||
            simulator.TryShootArrow(card.Owner, context.Card) is not { } arrow)
        {
            return;
        }

        using var attackContext = simulator.CreateAttackContext(context.CardPlay);
        // ImpaleTarget invokes the callback synchronously before returning.
        // ReSharper disable AccessToDisposedClosure
        simulator.ImpaleTarget(context.Target, arrow, () =>
        {
            var results = simulator.Damage(
                [context.Target],
                card.DynamicVars.Damage.BaseValue,
                ValueProp.Move | ValueProp.FromArrow,
                card.Owner.Creature,
                context.Card,
                context.CardPlay);
            attackContext.AddHit(results);

            // Yes, it's this ugly in vanilla too. Rain Shot bypasses ShootArrowAtTarget
            // and removes all three powers by hand.
            simulator.RemovePower<AimPower>(card.Owner.Creature);
            simulator.RemovePower<QuietusPower>(card.Owner.Creature);
            simulator.RemovePower<DislikeYouPower>(context.Target);

            context.AddSplashHit(attackContext, results);
        }, context.Card);
        // ReSharper restore AccessToDisposedClosure
    }

    public static void RecallOnPlay(Recall card, CardOnPlayMirrorContext context)
    {
        DislodgePlayersArrows(card, context);
    }

    public static void RepeatShotOnPlay(RepeatShot card, CardOnPlayMirrorContext context)
    {
        var hitCount = context.ResolveEnergyXValue();
        if (hitCount > 0)
        {
            ShootArrowAtTarget(card, context, hitCount);
        }
    }

    public static void TrickShotOnPlay(TrickShot card, CardOnPlayMirrorContext context)
    {
        if (ShootArrowAtTarget(card, context))
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void TwinShotOnPlay(TwinShot card, CardOnPlayMirrorContext context)
    {
        ShootArrowAtTarget(card, context, card.DynamicVars.HitCount.IntValue);
    }

    public static void UprootOnPlay(Uproot card, CardOnPlayMirrorContext context)
    {
        if (DislodgePlayersArrows(card, context))
        {
            context.ApplyPower<VulnerablePower>(context.Target);
        }
    }

    public static void WrestOnPlay(Wrest card, CardOnPlayMirrorContext context)
    {
        if (DislodgePlayersArrows(card, context))
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    private static AttackCommand CreateArrowAttack(CardModel card, CardOnPlayMirrorContext context, int hitCount = 1)
    {
        return DamageCmd.Attack(card.DynamicVars.Damage.BaseValue)
            .WithHitCount(hitCount)
            .FromArrow()
            .FromCard(card, context.CardPlay)
            .Targeting(context.Target);
    }

    private static bool ShootArrowAtTarget(CardModel card, CardOnPlayMirrorContext context, int hitCount = 1)
    {
        var command = CreateArrowAttack(card, context, hitCount);
        return context.Simulator.ShootArrowAtTarget(context.Target, card.Owner, context.Card, command);
    }

    private static bool DislodgePlayersArrows(CardModel card, CardOnPlayMirrorContext context)
    {
        var dislodged = false;
        while (context.Simulator.CreatureIsImpaledByPlayersArrow(context.Target, card.Owner))
        {
            context.Simulator.DislodgeArrow(context.Target, context.CardPlay.Player, context.Card);
            dislodged = true;
        }

        return dislodged;
    }
}
