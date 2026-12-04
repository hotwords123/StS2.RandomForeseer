using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

internal static class DoomPowerMirrors
{
    public static void BeforeSideTurnEnd(DoomPower power, SideTurnEndMirrorContext context)
    {
        if (context.Side != CombatSide.Player && ShouldDoomTrigger(power, context))
        {
            KillDoomedCreatures(context.Simulator, context.State.GetCreaturesOnSide(context.Side));
        }
    }

    public static void AfterSideTurnEnd(DoomPower power, SideTurnEndMirrorContext context)
    {
        if (context.Side != CombatSide.Enemy && ShouldDoomTrigger(power, context))
        {
            KillDoomedCreatures(context.Simulator, context.State.GetCreaturesOnSide(context.Side));
        }
    }

    /// <summary>
    /// Mirrors <see cref="DoomPower.ShouldDoomTrigger"/>.
    /// </summary>
    private static bool ShouldDoomTrigger(DoomPower power, SideTurnEndMirrorContext context)
    {
        return !context.Simulator.IsOverOrEnding &&
               context.Participants.Contains(power.Owner) &&
               context.State.GetCreature(power.Owner).IsAlive &&
               IsOwnerDoomed(context.State, power) &&
               GetDoomedCreatures(context.State, context.State.GetCreaturesOnSide(context.Side)).First() == power.Owner;
    }

    /// <summary>See <see cref="DoomPower.DoomKill"/>.</summary>
    public static void KillDoomedCreatures(CombatPredictionSimulator simulator, IReadOnlyList<Creature> candidates)
    {
        var creatures = GetDoomedCreatures(simulator.State, candidates).ToArray();
        if (creatures.Length == 0)
        {
            return;
        }

        // AfterDiedToDoom and the remaining death lifecycle are not fully mirrored.
        simulator.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);

        foreach (var creature in creatures)
        {
            if (simulator.State.GetCreature(creature).IsAlive && simulator.State.Creatures.Contains(creature))
            {
                simulator.Kill(creature);
            }
        }

        // TODO: Hook.AfterDiedToDoom
    }

    /// <summary>Mirrors <see cref="DoomPower.GetDoomedCreatures(IReadOnlyList{Creature})"/>.</summary>
    private static IEnumerable<Creature> GetDoomedCreatures(
        CombatPredictionState state,
        IReadOnlyList<Creature> candidates)
    {
        return candidates.Where(creature =>
            state.GetPower<DoomPower>(creature) is { } power && IsOwnerDoomed(state, power));
    }

    private static bool IsOwnerDoomed(CombatPredictionState state, DoomPower power)
    {
        return state.GetCreature(power.Owner).CurrentHp <= state.GetPowerAmount(power);
    }
}
