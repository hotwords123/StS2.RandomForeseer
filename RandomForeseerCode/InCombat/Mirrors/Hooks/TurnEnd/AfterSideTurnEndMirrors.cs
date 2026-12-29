using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Attack;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

using Registry = MethodMirrorRegistry<AbstractModel, SideTurnEndMirrorContext>;

/// <summary>
/// Mirrors <see cref="AbstractModel.AfterSideTurnEnd"/> and <see cref="AbstractModel.AfterSideTurnEndLate"/>.
/// </summary>
internal static class AfterSideTurnEndMirrors
{
    private static readonly MirrorMethodSpec AfterSideTurnEnd = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterSideTurnEnd),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>)]);

    private static readonly MirrorMethodSpec AfterSideTurnEndLate = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterSideTurnEndLate),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>)]);

    private static readonly Registry Registry = CreateRegistry();
    private static readonly Registry LateRegistry = CreateLateRegistry();

    // Both passes silently skip unregistered callbacks, many of which only prepare a later turn.
    // Deferred draws can trigger autoplay here. Model relevant expirations in listener order
    // or a later play can still see an expired power.
    public static void Invoke(AbstractModel listener, SideTurnEndMirrorContext context)
    {
        Registry.TryInvokeRegistered(listener, context, out _);
    }

    public static void InvokeLate(AbstractModel listener, SideTurnEndMirrorContext context)
    {
        LateRegistry.TryInvokeRegistered(listener, context, out _);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterSideTurnEnd);

        registry.Register<BorrowedTimePower>(RemovePowerIfParticipant);
        registry.Register<BurstPower>(RemovePowerIfParticipant);
        registry.Register<ConstrictPower>(HandleConstrictPower);
        registry.Register<ConsumingShadowPower>(HandleConsumingShadowPower);
        registry.Register<CorrosiveWavePower>(RemovePowerIfParticipant);
        registry.Register<DarkEmbracePower>(HandleDarkEmbracePower);
        registry.Register<DemisePower>(HandleDemisePower);
        registry.Register<DoomPower>(DoomPowerMirrors.AfterSideTurnEnd);
        registry.Register<DoubleDamagePower>(DecrementPowerIfParticipant);
        registry.Register<DuplicationPower>(RemovePowerIfParticipant);
        registry.Register<EncorePower>(RemovePowerIfParticipant);
        registry.Register<HellraiserPower>(HandleHellraiserPower);
        registry.Register<JugglingPower>(HandleJugglingPower);
        registry.Register<LagavulinMatriarchDominionPower>(HandleLagavulinMatriarchDominionPower);
        registry.Register<MagicBombPower>(HandleMagicBombPower);
        registry.Register<MonologuePower>(HandleMonologuePower);
        registry.Register<NoDrawPower>(RemovePowerIfParticipant);
        registry.Register<OblivionPower>(HandleOblivionPower);
        registry.Register<OneTwoPunchPower>(RemovePowerIfParticipant);
        registry.Register<PanachePower>(HandlePanachePower);
        registry.Register<QuietusPower>(RemovePowerIfParticipant);
        registry.Register<RagePower>(RemovePowerIfParticipant);
        registry.Register<ReboundPower>(RemovePowerIfParticipant);
        registry.Register<RingingPower>(RemovePowerIfParticipant);
        registry.Register<RitualPower>(HandleRitualPower);
        registry.Register<ShadowmeldPower>(RemovePowerIfParticipant);
        registry.Register<ShrinkPower>(HandleShrinkPower);
        registry.Register<SkittishPower>(HandleSkittishPower);
        registry.Register<SmoggyPower>(HandleSmoggyPower);
        registry.Register<TangledPower>(RemovePowerIfParticipant);
        registry.Register<TenderPower>(HandleTenderPower);
        registry.Register<TemporaryStrengthPower>(TemporaryPowerMirrors.AfterSideTurnEnd);
        registry.Register<TemporaryDexterityPower>(TemporaryPowerMirrors.AfterSideTurnEnd);
        registry.Register<TemporaryFocusPower>(TemporaryPowerMirrors.AfterSideTurnEnd);
        registry.Register<TemporaryThornsPower>(TemporaryPowerMirrors.AfterSideTurnEndThorns);

        registry.Register<JossPaper>(JossPaperMirrors.AfterSideTurnEnd);
        registry.Register<Kusarigama>(HandleKusarigama);
        registry.Register<LunarPastry>(HandleLunarPastry);
        registry.Register<ParryingShield>(HandleParryingShield);

        return registry;
    }

    private static Registry CreateLateRegistry()
    {
        var registry = new Registry(AfterSideTurnEndLate);

        registry.Register<DisintegrationPower>(HandleDisintegrationPower);
        registry.Register<InsatiableDominionPower>(HandleInsatiableDominionPower);

        return registry;
    }

    private static void HandleConstrictPower(ConstrictPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.Damage(
                power.Owner,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleConsumingShadowPower(ConsumingShadowPower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) ||
            power.Owner.Player is not { } player ||
            context.State.GetPlayerCombatState(player).OrbQueue.Orbs.Count == 0)
        {
            return;
        }

        for (var i = 0; i < context.State.GetPowerAmount(power); i++)
        {
            context.Simulator.OrbEvokeLast(player);
        }
    }

    private static void HandleDarkEmbracePower(DarkEmbracePower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) || power.Owner.Player is not { } player)
        {
            return;
        }

        var state = context.StateStore.Get(power, () => new DarkEmbracePredictionState(power));
        context.Simulator.Draw(player, context.State.GetPowerAmount(power) * state.EtherealCount);
        state.EtherealCount = 0;
    }

    private static void HandleDemisePower(DemisePower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.Damage(
                power.Owner,
                context.State.GetPowerAmount(power),
                DamageProps.nonCardHpLoss,
                dealer: null);
        }
    }

    private static void HandleDisintegrationPower(DisintegrationPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.Damage(
                power.Owner,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleHellraiserPower(HellraiserPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            var state = context.StateStore.Get(power, () => new HellraiserPredictionState(power));
            state.InfiniteAutoPlaysThisTurn = 0;
        }
    }

    private static void HandleInsatiableDominionPower(InsatiableDominionPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.Damage(power.Owner, power.DynamicVars.Damage, dealer: null);
        }
    }

    private static void HandleJugglingPower(JugglingPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            var state = context.StateStore.Get(power, () => new JugglingPredictionState(power));
            state.AttacksPlayedThisTurn = 0;
        }
    }

    private static void HandleLagavulinMatriarchDominionPower(
        LagavulinMatriarchDominionPower power,
        SideTurnEndMirrorContext context)
    {
        if (context.Side != CombatSide.Player || !context.Participants.Contains(power.Owner))
        {
            return;
        }

        context.Simulator.ApplyPower<StrengthPower>(
            power.Owner,
            -context.State.GetPowerAmount(power),
            applier: null,
            cardSource: null);
        context.Simulator.ApplyPower<DexterityPower>(
            power.Owner,
            -context.State.GetPowerAmount(power),
            applier: null,
            cardSource: null);
        context.Simulator.RemovePower(power);
    }

    private static void HandleMagicBombPower(MagicBombPower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) ||
            power.Applier is not { } applier ||
            !context.State.GetCreature(applier).IsAlive)
        {
            return;
        }

        context.Simulator.Damage(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered, power.Owner);
        context.Simulator.RemovePower(power);
    }

    private static void HandleMonologuePower(MonologuePower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.RemovePower(power);

            var state = context.StateStore.Get(power, () => new MonologuePredictionState(power));
            context.Simulator.ApplyPower<StrengthPower>(power.Owner, -state.StrengthApplied, power.Owner, null);
        }
    }

    private static void HandleOblivionPower(OblivionPower power, SideTurnEndMirrorContext context)
    {
        if (context.Side == CombatSide.Player)
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static void HandlePanachePower(PanachePower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            var state = context.StateStore.Get(power, () => new PanachePredictionState(power));
            state.CardsLeft = PanachePower._baseCardsLeft;
        }
    }

    private static void HandleRitualPower(RitualPower power, SideTurnEndMirrorContext context)
    {
        // Only the player turn ends in this preview. Newly applied enemy Ritual skips its own turn end.
        if (context.Side == CombatSide.Player && context.Participants.Contains(power.Owner))
        {
            context.Simulator.ApplyPower<StrengthPower>(
                power.Owner,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleShrinkPower(ShrinkPower power, SideTurnEndMirrorContext context)
    {
        if (context.State.GetPowerAmount(power) >= 0)
        {
            DecrementPowerIfParticipant(power, context);
        }
    }

    private static void HandleSkittishPower(SkittishPower power, SideTurnEndMirrorContext context)
    {
        if (context.Side != power.Owner.Side)
        {
            var state = context.StateStore.Get(power, () => new SkittishPredictionState(power));
            state.HasGainedBlockThisTurn = false;
        }
    }

    private static void HandleSmoggyPower(SmoggyPower power, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) || power.Owner.Player is not { } player)
        {
            return;
        }

        foreach (var card in context.State.GetPlayerCombatState(player).AllCards.ToArray())
        {
            if (card.Preview.Affliction is Smog)
            {
                context.Simulator.ClearAffliction(card);
            }
        }
    }

    private static void HandleTenderPower(TenderPower power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            var state = context.StateStore.Get(power, () => new TenderPredictionState(power));
            context.Simulator.ApplyPower<StrengthPower>(
                power.Owner,
                state.CardsPlayedThisTurn,
                power.Applier,
                null);
            context.Simulator.ApplyPower<DexterityPower>(
                power.Owner,
                state.CardsPlayedThisTurn,
                power.Applier,
                null);
            state.CardsPlayedThisTurn = 0;
        }
    }

    private static void HandleKusarigama(Kusarigama relic, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(relic.Owner.Creature))
        {
            var state = context.StateStore.Get(relic, () => new CounterPredictionState(relic._attacksPlayedThisTurn));
            state.Value = 0;
        }
    }

    private static void HandleLunarPastry(LunarPastry relic, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(relic.Owner.Creature))
        {
            context.Simulator.GainStars(relic.Owner, relic.DynamicVars.Stars.BaseValue);
        }
    }

    private static void HandleParryingShield(ParryingShield relic, SideTurnEndMirrorContext context)
    {
        if (!context.Participants.Contains(relic.Owner.Creature) ||
            context.State.GetCreature(relic.Owner.Creature).Block < relic.DynamicVars.Block.BaseValue)
        {
            return;
        }

        var target = context.Simulator.SelectRandomTarget(context.State.HittableEnemies);
        if (target is not null)
        {
            context.Simulator.Damage(target, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void DecrementPowerIfParticipant(PowerModel power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.DecrementPower(power);
        }
    }

    private static void RemovePowerIfParticipant(PowerModel power, SideTurnEndMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.RemovePower(power);
        }
    }
}
