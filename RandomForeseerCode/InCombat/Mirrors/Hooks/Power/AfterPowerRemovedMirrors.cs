using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

using Registry = MethodMirrorRegistry<PowerModel, AfterPowerRemovedMirrorContext>;

/// <summary>
/// Mirrors <see cref="PowerModel.AfterRemoved"/>.
/// </summary>
internal static class AfterPowerRemovedMirrors
{
    private static readonly MirrorMethodSpec AfterRemoved = new(
        typeof(PowerModel),
        nameof(PowerModel.AfterRemoved),
        ReflectionFlags.PublicInstance,
        [typeof(Creature)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(CombatPredictionSimulator simulator, PowerModel power, Creature oldOwner)
    {
        Registry.Invoke(power, new() { Simulator = simulator, OldOwner = oldOwner });
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterRemoved);
        registry.Register<BurrowedPower>(HandleBurrowedPower);
        registry.Register<CoveredPower>(HandleCoveredPower);
        registry.Register<DampenPower>(HandleDampenPower);
        registry.Register<HexPower>(HandleHexPower);
        registry.Register<InterceptPower>(HandleInterceptPower);
        registry.Register<RingingPower>(HandleRingingPower);
        registry.Register<SandpitPower>(HandleSandpitPower);
        registry.Register<SwordSagePower>(HandleSwordSagePower);
        registry.Register<TangledPower>(HandleTangledPower);
        registry.Register<TankPower>(HandleTankPower);
        registry.Register<VitalSparkPower>(HandleVitalSparkPower);

        // These overrides stop audiovisual effects or notify Shiv views that their keywords changed.
        registry.RegisterIgnored<DemonFormPower>();
        registry.RegisterIgnored<EchoFormPower>();
        registry.RegisterIgnored<PhantomBladesPower>();
        registry.RegisterIgnored<ReaperFormPower>();
        registry.RegisterIgnored<SerpentFormPower>();
        registry.RegisterIgnored<ShrinkPower>();
        registry.RegisterIgnored<SlumberPower>();
        registry.RegisterIgnored<VoidFormPower>();

        return registry;
    }

    private static void HandleBurrowedPower(BurrowedPower _, AfterPowerRemovedMirrorContext context)
    {
        context.Simulator.LoseBlock(context.OldOwner, context.State.GetCreature(context.OldOwner).Block, null);
    }

    private static void HandleCoveredPower(CoveredPower power, AfterPowerRemovedMirrorContext context)
    {
        if (power.Applier is not { } applier ||
            context.State.GetPower<InterceptPower>(applier) is not { } intercept ||
            context.State.GetPowerInstances<CoveredPower>(context.OldOwner).Any(covered => covered.Applier == applier))
        {
            return;
        }

        var state = context.StateStore.Get(intercept, () => new InterceptPredictionState(intercept));
        state.CoveredCreatures.Remove(context.OldOwner);
        if (state.CoveredCreatures.Count == 0)
        {
            context.Simulator.RemovePower(intercept);
        }
    }

    private static void HandleDampenPower(DampenPower power, AfterPowerRemovedMirrorContext context)
    {
        foreach (var (card, levels) in power.GetInternalData<DampenPower.Data>().downgradedCardsToOldUpgradeLevels)
        {
            if (context.State.FindCard(card) is not { } predicted)
            {
                continue;
            }

            for (var i = 0; i < levels; i++)
            {
                context.Simulator.Upgrade(predicted);
            }
        }
    }

    private static void HandleHexPower(HexPower _, AfterPowerRemovedMirrorContext context)
    {
        ClearAfflictions<Hexed>(context.OldOwner, context);
    }

    private static void HandleInterceptPower(InterceptPower _, AfterPowerRemovedMirrorContext context)
    {
        RemovePowersAppliedToTeammates<CoveredPower>(context);
    }

    private static void HandleRingingPower(RingingPower _, AfterPowerRemovedMirrorContext context)
    {
        ClearAfflictions<Ringing>(context.OldOwner, context);
    }

    private static void HandleSandpitPower(SandpitPower power, AfterPowerRemovedMirrorContext context)
    {
        if (context.State.GetCreature(context.OldOwner).IsDead ||
            power.Target is not { } target || context.State.GetCreature(target).IsDead)
        {
            return;
        }

        // Player death also force-kills the player's living Osty.
        context.Simulator.Kill(target, force: true);
    }

    private static void HandleSwordSagePower(SwordSagePower power, AfterPowerRemovedMirrorContext context)
    {
        if (context.OldOwner.Player?.PlayerCombatState is null)
        {
            return;
        }

        var amount = context.State.GetPowerAmount(power);
        foreach (var card in context.State.GetPlayerCombatState(context.OldOwner.Player).AllCards)
        {
            if (card.Preview is SovereignBlade)
            {
                card.MutablePreview.BaseReplayCount -= amount;
            }
        }
    }

    private static void HandleTangledPower(TangledPower _, AfterPowerRemovedMirrorContext context)
    {
        ClearAfflictions<Entangled>(context.OldOwner, context);
    }

    private static void HandleTankPower(TankPower _, AfterPowerRemovedMirrorContext context)
    {
        RemovePowersAppliedToTeammates<GuardedPower>(context);
    }

    private static void HandleVitalSparkPower(VitalSparkPower _, AfterPowerRemovedMirrorContext context)
    {
        if (!context.State.ContainsCreature(context.OldOwner))
        {
            return;
        }

        foreach (var ally in context.State.Allies)
        {
            ClearAfflictions<Tainted>(ally, context);
        }
    }

    private static void ClearAfflictions<T>(Creature owner, AfterPowerRemovedMirrorContext context)
        where T : AfflictionModel
    {
        if (owner.Player?.PlayerCombatState is null)
        {
            return;
        }

        foreach (var card in context.State.GetPlayerCombatState(owner.Player).AllCards)
        {
            if (card.Preview.Affliction is T)
            {
                context.Simulator.ClearAffliction(card);
            }
        }
    }

    private static void RemovePowersAppliedToTeammates<T>(AfterPowerRemovedMirrorContext context)
        where T : PowerModel
    {
        var oldOwner = context.OldOwner;
        if (!context.State.ContainsCreature(oldOwner))
        {
            return;
        }

        var powers = context.State.GetTeammatesOf(oldOwner)
            .SelectMany(teammate => context.State.GetPowerInstances<T>(teammate))
            .Where(power => power.Applier == oldOwner)
            .ToList();
        foreach (var power in powers)
        {
            context.Simulator.RemovePower(power);
        }
    }
}

internal sealed class InterceptPredictionState(InterceptPower power)
{
    public HashSet<Creature> CoveredCreatures { get; } = [.. power.GetInternalData<InterceptPower.Data>().coveredCreatures];
}

internal sealed class AfterPowerRemovedMirrorContext : CombatMirrorContext<PowerModel>
{
    public required Creature OldOwner { get; init; }
}
