using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Energy;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

internal static class BlackHolePowerMirrors
{
    public static void AfterStarsGained(BlackHolePower power, AfterStarsGainedMirrorContext context)
    {
        if (context.Amount > 0 && context.Gainer == power.Owner.Player)
        {
            DealDamageToAllEnemies(power, context.Simulator);
        }
    }

    public static void AfterCardPlayed(BlackHolePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.CardPlay.Resources.StarsSpent > 0 &&
            context.PreviewCard.Owner == power.Owner.Player &&
            context.CardPlay.IsLastInSeries)
        {
            DealDamageToAllEnemies(power, context.Simulator);
        }
    }

    /// <summary>Mirrors <see cref="BlackHolePower.DealDamageToAllEnemies"/>.</summary>
    private static void DealDamageToAllEnemies(BlackHolePower power, CombatPredictionSimulator simulator)
    {
        simulator.Damage(
            simulator.State.HittableEnemies,
            simulator.State.GetPowerAmount(power),
            ValueProp.Unpowered,
            power.Owner);
    }
}
