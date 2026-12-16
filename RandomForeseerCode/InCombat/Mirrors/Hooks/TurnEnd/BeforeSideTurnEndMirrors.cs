using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

using Registry = MethodMirrorRegistry<AbstractModel, SideTurnEndMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.BeforeSideTurnEnd.
internal static class BeforeSideTurnEndMirrors
{
    private static readonly MirrorMethodSpec BeforeSideTurnEndVeryEarly = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforeSideTurnEndVeryEarly),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>)]);

    private static readonly MirrorMethodSpec BeforeSideTurnEndEarly = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforeSideTurnEndEarly),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>)]);

    private static readonly MirrorMethodSpec BeforeSideTurnEnd = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforeSideTurnEnd),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>)]);

    private static readonly Registry VeryEarlyRegistry = CreateVeryEarlyRegistry();
    private static readonly Registry EarlyRegistry = CreateEarlyRegistry();
    private static readonly Registry Registry = CreateRegistry();

    public static void InvokeVeryEarly(AbstractModel listener, SideTurnEndMirrorContext context)
    {
        VeryEarlyRegistry.Invoke(listener, context);
    }

    public static void InvokeEarly(AbstractModel listener, SideTurnEndMirrorContext context)
    {
        EarlyRegistry.Invoke(listener, context);
    }

    public static void Invoke(AbstractModel listener, SideTurnEndMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateVeryEarlyRegistry()
    {
        var registry = new Registry(BeforeSideTurnEndVeryEarly);

        registry.Register<Orichalcum>(OrichalcumMirrors.BeforeSideTurnEndVeryEarly);
        registry.Register<FakeOrichalcum>(OrichalcumMirrors.BeforeSideTurnEndVeryEarly);
        // Asleep removes Plating at the end of the monster's turn, beyond the last predicted move.
        registry.RegisterIgnored<AsleepPower>();

        return registry;
    }

    private static Registry CreateEarlyRegistry()
    {
        var registry = new Registry(BeforeSideTurnEndEarly);

        registry.Register<PlatingPower>(HandlePlatingPower);
        registry.Register<RegenPower>(HandleRegenPower);
        registry.Register<PaelsEye>(PaelsEyeMirrors.BeforeSideTurnEndEarly);

        return registry;
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(BeforeSideTurnEnd);

        registry.Register<Orichalcum>(OrichalcumMirrors.BeforeSideTurnEnd);
        registry.Register<FakeOrichalcum>(OrichalcumMirrors.BeforeSideTurnEnd);
        registry.Register<CloakClasp>(HandleCloakClasp);
        registry.Register<ObsidianVice>(HandleObsidianVice);
        registry.Register<RippleBasin>(HandleRippleBasin);
        registry.Register<HailstormPower>(HandleHailstormPower);
        registry.Register<ScreamingFlagon>(HandleScreamingFlagon);
        registry.Register<StoneCalendar>(HandleStoneCalendar);
        registry.Register<Storyteller>(HandleStoryteller);
        registry.Register<TheBombPower>(HandleTheBombPower);
        registry.Register<DoomPower>(DoomPowerMirrors.BeforeSideTurnEnd);
        registry.Register<Regret>(HandleRegret);
        registry.Register<ChainsOfBindingPower>(HandleChainsOfBindingPower);

        // Pael's Tears only records whether the owner has energy left for a bonus next turn.
        registry.RegisterIgnored<PaelsTears>();
        // This Sandpit callback only repositions creatures at enemy turn end.
        registry.RegisterIgnored<SandpitPower>();

        return registry;
    }

    private static void HandlePlatingPower(PlatingPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleRegenPower(RegenPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner) && context.State.GetCreature(power.Owner).IsAlive)
        {
            context.Simulator.Heal(power.Owner, context.State.GetPowerAmount(power));
            context.Simulator.DecrementPower(power);
        }
    }

    private static void HandleCloakClasp(CloakClasp relic, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(relic.Owner.Creature))
        {
            return;
        }

        var cardsInHand = context.State.GetPlayerCombatState(relic.Owner).Hand.Cards.Count;
        if (cardsInHand <= 0)
        {
            return;
        }

        context.Simulator.GainBlock(
            relic.Owner.Creature,
            cardsInHand * relic.DynamicVars.Block.BaseValue,
            ValueProp.Unpowered);
    }

    private static void HandleRippleBasin(RippleBasin relic, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(relic.Owner.Creature) ||
            context.History.CardPlaysFinishedThisTurn.Any(cardPlay =>
                cardPlay.Player == relic.Owner && cardPlay.Card.Type == CardType.Attack))
        {
            return;
        }

        context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
    }

    private static void HandleObsidianVice(ObsidianVice relic, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(relic.Owner.Creature))
        {
            return;
        }

        var cardsInHand = context.State.GetPlayerCombatState(relic.Owner).Hand.Cards.Count;
        if (cardsInHand != 0 && context.Simulator.SelectRandomTarget(context.State.HittableEnemies) is { } target)
        {
            context.Simulator.Damage(
                target,
                relic.DynamicVars.Damage.BaseValue * cardsInHand,
                ValueProp.Unpowered,
                relic.Owner.Creature);
        }
    }

    private static void HandleHailstormPower(HailstormPower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) ||
            power.Owner.Player is not { } player)
        {
            return;
        }

        var frostCount = context.State.GetPlayerCombatState(player).OrbQueue.Orbs
            .Count(static orb => orb is FrostOrb);
        if (frostCount >= power.DynamicVars[HailstormPower.frostOrbKey].IntValue)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleScreamingFlagon(ScreamingFlagon relic, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(relic.Owner.Creature) &&
            context.State.GetPlayerCombatState(relic.Owner).Hand.IsEmpty)
        {
            context.Simulator.Damage(context.State.HittableEnemies, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void HandleStoneCalendar(StoneCalendar relic, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(relic.Owner.Creature) &&
            relic.Owner.PlayerCombatState?.TurnNumber == relic.DynamicVars[StoneCalendar._damageTurnKey].IntValue)
        {
            context.Simulator.Damage(context.State.HittableEnemies, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void HandleStoryteller(Storyteller relic, SideTurnEndMirrorContext context)
    {
        var owner = relic.Owner.Creature;
        if (context.Participants.Contains(owner))
        {
            var amount = relic.DynamicVars[Storyteller.EndOfTurnAimKey].BaseValue;
            context.Simulator.ApplyPower<AimPower>(owner, amount, owner, null);
        }
    }

    private static void HandleTheBombPower(TheBombPower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner))
        {
            return;
        }

        if (context.State.GetPowerAmount(power) > 1)
        {
            context.Simulator.DecrementPower(power);
            return;
        }

        context.Simulator.Damage(context.State.HittableEnemies, power.DynamicVars.Damage, power.Owner);
        context.Simulator.RemovePower(power);
    }

    private static void HandleRegret(Regret card, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(card.Owner.Creature))
        {
            return;
        }

        var ownerState = context.State.GetPlayerCombatState(card.Owner);
        if (ownerState.Hand.Find(card) is not { } predictedCard)
        {
            return;
        }

        var previewCard = (Regret)predictedCard.MutablePreview;
        previewCard.CardsInHand = ownerState.Hand.Cards.Count;
    }

    private static void HandleChainsOfBindingPower(
        ChainsOfBindingPower power,
        SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) ||
            power.Owner.Player is not { } player)
        {
            return;
        }

        foreach (var card in context.State.GetPlayerCombatState(player).AllCards)
        {
            if (card.Preview.Affliction is Bound)
            {
                context.Simulator.ClearAffliction(card);
            }
        }
    }
}
