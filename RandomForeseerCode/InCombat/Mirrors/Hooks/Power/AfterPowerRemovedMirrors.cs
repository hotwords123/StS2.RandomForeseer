using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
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
        registry.Register<SandpitPower>(HandleSandpitPower);
        return registry;
    }

    private static void HandleBurrowedPower(BurrowedPower _, AfterPowerRemovedMirrorContext context)
    {
        context.Simulator.LoseBlock(context.OldOwner, context.State.GetCreature(context.OldOwner).Block, null);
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
}

internal sealed class AfterPowerRemovedMirrorContext : CombatMirrorContext<PowerModel>
{
    public required Creature OldOwner { get; init; }
}
