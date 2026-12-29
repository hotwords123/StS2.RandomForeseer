using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

using Registry = MethodMirrorRegistry<PowerModel, PowerAppliedMirrorContext>;

/// <summary>
/// Mirrors model-specific PowerModel application lifecycle methods.
/// </summary>
internal static class PowerAppliedMirrors
{
    private static readonly MirrorMethodSpec BeforeApplied = new(
        typeof(PowerModel),
        nameof(PowerModel.BeforeApplied),
        ReflectionFlags.PublicInstance,
        [typeof(Creature), typeof(decimal), typeof(Creature), typeof(CardModel)]);

    private static readonly MirrorMethodSpec AfterApplied = new(
        typeof(PowerModel),
        nameof(PowerModel.AfterApplied),
        ReflectionFlags.PublicInstance,
        [typeof(Creature), typeof(CardModel)]);

    private static readonly Registry BeforeRegistry = CreateBeforeRegistry();
    private static readonly Registry AfterRegistry = CreateAfterRegistry();

    private static Registry CreateBeforeRegistry()
    {
        var registry = new Registry(BeforeApplied);
        registry.Register<TemporaryStrengthPower>(TemporaryPowerMirrors.BeforeApplied);
        registry.Register<TemporaryDexterityPower>(TemporaryPowerMirrors.BeforeApplied);
        registry.Register<TemporaryFocusPower>(TemporaryPowerMirrors.BeforeApplied);
        registry.Register<TemporaryThornsPower>(TemporaryPowerMirrors.BeforeApplied);
        registry.Register<VoidFormPower>(VoidFormPowerMirrors.BeforeApplied);
        return registry;
    }

    private static Registry CreateAfterRegistry()
    {
        var registry = new Registry(AfterApplied);
        registry.Register<CoveredPower>(HandleCoveredPower);
        registry.Register<FeralPower>(HandleFeralPower);
        // Guarded and Impaled only set the applier's display name.
        registry.RegisterIgnored<GuardedPower>();
        registry.RegisterIgnored<ImpaledPower>();
        registry.Register<JugglingPower>(HandleJugglingPower);
        registry.Register<LullabyPower>(HandleLullabyPower);
        // AfterApplied only notifies existing Shivs. TryModifyKeywordsInCombat grants Retain
        // while the power is present, including for Shivs generated later.
        registry.RegisterIgnored<PhantomBladesPower>();
        registry.Register<PlatingPower>(HandlePlatingPower);
        registry.Register<TankPower>(HandleTankPower);
        registry.RegisterIgnored<VoidFormPower>();
        return registry;
    }

    private static void HandleCoveredPower(CoveredPower power, PowerAppliedMirrorContext context)
    {
        if (power.Applier is not { } applier)
        {
            return;
        }

        var intercept = context.State.GetPower<InterceptPower>(applier) ??
            context.Simulator.ApplyPower<InterceptPower>(applier, 1m, power.Owner, cardSource: null);
        if (intercept is null)
        {
            return;
        }

        var state = context.StateStore.Get(intercept, () => new InterceptPredictionState(intercept));
        state.CoveredCreatures.Add(power.Owner);
    }

    private static void HandleFeralPower(FeralPower power, PowerAppliedMirrorContext context)
    {
        var state = context.StateStore.Get(power, () => new FeralPredictionState(power));
        state.ZeroCostAttacksPlayed = context.History.CardPlaysStartedThisTurn.Count(cardPlay =>
            cardPlay.Player == power.Owner.Player && cardPlay.Card.Type == CardType.Attack &&
            cardPlay.Resources.EnergyValue == 0);
    }

    private static void HandleJugglingPower(JugglingPower power, PowerAppliedMirrorContext context)
    {
        var state = context.StateStore.Get(power, () => new JugglingPredictionState(power));
        state.AttacksPlayedThisTurn = context.History.CardPlaysStartedThisTurn.Count(cardPlay =>
            cardPlay.Player == power.Owner.Player && cardPlay.Card.Type == CardType.Attack);
    }

    private static void HandleLullabyPower(LullabyPower power, PowerAppliedMirrorContext context)
    {
        if (power.Owner.Player is { } player &&
            MelodyMirrors.AllMelodiesCompletion(context.Simulator, player) is { } completion)
        {
            var state = context.StateStore.Get(power, () => new LullabyPredictionState(power));
            state.PaidCompletions.Add(completion);
        }
    }

    private static void HandlePlatingPower(PlatingPower power, PowerAppliedMirrorContext context)
    {
        if (power.Owner.Side == CombatSide.Enemy)
        {
            power.DynamicVars["Decrement"].BaseValue = context.RunState.Players.Count;
        }
    }

    private static void HandleTankPower(TankPower power, PowerAppliedMirrorContext context)
    {
        var owner = power.Owner;
        foreach (var teammate in context.State.GetLivingPlayerTeammates(owner, includeSelf: false))
        {
            context.Simulator.ApplyPower<GuardedPower>(
                teammate,
                context.State.GetPowerAmount(power),
                owner,
                cardSource: null);
        }
    }

    public static void InvokeBefore(
        CombatPredictionSimulator simulator,
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource)
    {
        BeforeRegistry.Invoke(power, new()
        {
            Simulator = simulator,
            Target = target,
            Amount = amount,
            Applier = applier,
            CardSource = cardSource
        });
    }

    public static void InvokeAfter(
        CombatPredictionSimulator simulator,
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource)
    {
        AfterRegistry.Invoke(power, new()
        {
            Simulator = simulator,
            Target = target,
            Amount = amount,
            Applier = applier,
            CardSource = cardSource
        });
    }
}

internal sealed class PowerAppliedMirrorContext : CombatMirrorContext<PowerModel>
{
    public required Creature Target { get; init; }

    public required decimal Amount { get; init; }

    public required Creature? Applier { get; init; }

    public required PredictedCard? CardSource { get; init; }
}
