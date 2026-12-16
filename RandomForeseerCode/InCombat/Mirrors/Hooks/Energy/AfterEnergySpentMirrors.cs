using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Energy;

using Registry = MethodMirrorRegistry<AbstractModel, AfterEnergySpentMirrorContext>;

/// <summary>Mirrors <see cref="AbstractModel.AfterEnergySpent"/>.</summary>
internal static class AfterEnergySpentMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterEnergySpentMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterEnergySpent),
            [typeof(CardModel), typeof(int)]));
        registry.Register<OrbitPower>(HandleOrbitPower);
        return registry;
    }

    private static void HandleOrbitPower(OrbitPower power, AfterEnergySpentMirrorContext context)
    {
        var player = context.PreviewCard.Owner;
        if (player.Creature != power.Owner || context.Amount <= 0)
        {
            return;
        }

        var state = context.StateStore.Get(
            power,
            () => new OrbitPredictionState(power.GetInternalData<OrbitPower.Data>()));
        state.EnergySpent += context.Amount;
        var triggers = state.EnergySpent / OrbitPower._energyIncrement - state.TriggerCount;
        if (triggers > 0)
        {
            context.Simulator.GainEnergy(player, context.State.GetPowerAmount(power) * triggers);
            state.TriggerCount += triggers;
        }
    }

    private sealed class OrbitPredictionState(OrbitPower.Data data)
    {
        public int EnergySpent { get; set; } = data.energySpent;

        public int TriggerCount { get; set; } = data.triggerCount;
    }
}

internal sealed class AfterEnergySpentMirrorContext : CombatCardMirrorContext
{
    public required int Amount { get; init; }
}
