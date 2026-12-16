using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

/// <summary>Mirrors <see cref="PowerModel"/>.</summary>
internal static class PowerMirrors
{
    /// <summary>Mirrors <see cref="PowerModel.ShouldOwnerDeathTriggerFatal"/>.</summary>
    public static bool ShouldOwnerDeathTriggerFatal(PowerModel power, CombatPredictionState state)
    {
        return power switch
        {
            MinionPower => false,
            ReattachPower => state.GetTeammatesOf(power.Owner)
                .Where(other => other != power.Owner && state.HasPower<ReattachPower>(other))
                .All(other => state.GetCreature(other).IsDead),
            _ => power.ShouldOwnerDeathTriggerFatal()
        };
    }
}
