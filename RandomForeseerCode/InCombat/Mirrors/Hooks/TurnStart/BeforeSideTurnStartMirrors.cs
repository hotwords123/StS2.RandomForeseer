using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnStart;

using Registry = MethodMirrorRegistry<AbstractModel, SideTurnStartMirrorContext>;

/// <summary>
/// Mirrors <see cref="AbstractModel.BeforeSideTurnStart"/> for the enemy turn.
/// </summary>
internal static class BeforeSideTurnStartMirrors
{
    private static readonly MirrorMethodSpec BeforeSideTurnStart = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforeSideTurnStart),
        [typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IReadOnlyList<Creature>), typeof(ICombatState)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, SideTurnStartMirrorContext context)
    {
        Registry.TryInvokeRegistered(listener, context, out _);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(BeforeSideTurnStart);

        // Other vanilla overrides, including Plating's opening block, only affect player turns.
        registry.Register<HardenedShellPower>(HandleHardenedShellPower);
        registry.Register<TaintedPower>(HandleTaintedPower);

        return registry;
    }

    private static void HandleTaintedPower(TaintedPower power, SideTurnStartMirrorContext context)
    {
        if (context.Participants.Contains(power.Owner))
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static void HandleHardenedShellPower(HardenedShellPower power, SideTurnStartMirrorContext context)
    {
        context.StateStore.Get(power, () => new HardenedShellPredictionState(power)).DamageReceivedThisTurn = 0;
        context.State.GetCreature(power.Owner).HpDisplay = HpDisplay.Normal;
    }
}
