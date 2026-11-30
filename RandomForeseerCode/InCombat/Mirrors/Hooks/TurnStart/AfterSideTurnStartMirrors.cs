using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnStart;

using Registry = MethodMirrorRegistry<AbstractModel, SideTurnStartMirrorContext>;

/// <summary>
/// Mirrors <see cref="AbstractModel.AfterSideTurnStart"/> and <see cref="AbstractModel.AfterSideTurnStartLate"/> for the enemy turn.
/// </summary>
internal static class AfterSideTurnStartMirrors
{
    private static readonly MirrorMethodSpec AfterSideTurnStart = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterSideTurnStart),
        [typeof(CombatSide), typeof(IReadOnlyList<Creature>), typeof(ICombatState)]);

    private static readonly MirrorMethodSpec AfterSideTurnStartLate = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterSideTurnStartLate),
        [typeof(CombatSide), typeof(IReadOnlyList<Creature>), typeof(ICombatState)]);

    private static readonly Registry Registry = CreateRegistry();
    private static readonly Registry LateRegistry = CreateLateRegistry();

    public static void Invoke(AbstractModel listener, SideTurnStartMirrorContext context)
    {
        Registry.TryInvokeRegistered(listener, context, out _);
    }

    public static void InvokeLate(AbstractModel listener, SideTurnStartMirrorContext context)
    {
        LateRegistry.TryInvokeRegistered(listener, context, out _);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterSideTurnStart);

        // Other vanilla overrides require the player side or a participating player owner,
        // including Rampart's block for Turret Operator.
        registry.Register<SlowPower>(HandleSlowPower);
        registry.Register<PlatingPower>(HandlePlatingPower);
        registry.Register<PoisonPower>(HandlePoisonPower);

        return registry;
    }

    private static Registry CreateLateRegistry()
    {
        var registry = new Registry(AfterSideTurnStartLate);

        registry.Register<SandpitPower>(HandleSandpitPower);

        return registry;
    }

    private static void HandleSlowPower(SlowPower power, SideTurnStartMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.StateStore.Get(power, () => new CounterPredictionState(0)).Value = 0;
        }
    }

    private static void HandlePlatingPower(PlatingPower power, SideTurnStartMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner) && context.CombatState.RoundNumber > 1 &&
            context.StateStore.GetPowerAmount(power).IsActive)
        {
            context.Simulator.ModifyPowerAmount(power, -power.DynamicVars["Decrement"].BaseValue, null, null);
        }
    }

    private static void HandlePoisonPower(PoisonPower power, SideTurnStartMirrorContext context)
    {
        if (!context.Participants.Contains(power.Owner) || context.State.GetCreature(power.Owner).IsDead)
        {
            return;
        }

        var state = context.StateStore.GetPowerAmount(power);
        var extraTriggers = context.State.GetOpponentsOf(power.Owner)
            .Where(creature => context.State.GetCreature(creature).IsAlive)
            .Sum(creature => creature.GetPower<AccelerantPower>() is { } accelerant
                ? context.StateStore.GetPowerAmount(accelerant).Amount
                : 0);
        var hits = Math.Min(state.Amount, 1 + extraTriggers);
        for (var i = 0; i < hits; i++)
        {
            context.Simulator.Damage(power.Owner, state.Amount, ValueProp.Unblockable | ValueProp.Unpowered, null);
            if (context.State.GetCreature(power.Owner).IsDead)
            {
                break;
            }

            context.Simulator.ModifyPowerAmount(power, -1, null, null);
        }
    }

    private static void HandleSandpitPower(SandpitPower power, SideTurnStartMirrorContext context)
    {
        var state = context.StateStore.GetPowerAmount(power);
        if (!state.IsActive || context.State.GetCreature(power.Owner).IsDead)
        {
            return;
        }

        context.Simulator.ModifyPowerAmount(power, -1, null, null);
    }
}

