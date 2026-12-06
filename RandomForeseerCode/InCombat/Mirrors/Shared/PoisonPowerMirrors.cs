using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

internal static class PoisonPowerMirrors
{
    /// <summary>Mirrors <see cref="PoisonPower.Trigger"/>.</summary>
    public static void Trigger(PoisonPower power, CombatPredictionSimulator simulator)
    {
        var state = simulator.State;
        var owner = state.GetCreature(power.Owner);
        if (owner.IsDead)
        {
            return;
        }

        var extraTriggers = state.GetOpponentsOf(power.Owner)
            .Where(creature => state.GetCreature(creature).IsAlive)
            .Sum(state.GetPowerAmount<AccelerantPower>);
        var hits = Math.Min(state.GetPowerAmount(power), 1 + extraTriggers);
        for (var i = 0; i < hits; i++)
        {
            simulator.Damage(power.Owner, state.GetPowerAmount(power), DamageProps.nonCardHpLoss, null);
            if (owner.IsDead)
            {
                break;
            }

            simulator.DecrementPower(power);
        }
    }
}
