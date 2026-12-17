using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;
using RandomForeseer.InCombat.Mirrors.Hooks.Death;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

/// <summary>Mirrors <see cref="ImpaledPower"/>.</summary>
internal static class ImpaledPowerMirrors
{
    /// <summary>Mirrors <see cref="ImpaledPower.Arrows"/>.</summary>
    public static IReadOnlyList<SimArrowSlot> GetArrows(ImpaledPower power, CombatPredictionSimulator simulator) =>
        GetState(power, simulator).Arrows;

    // Vanilla can yield with the power attached before adding the first arrow or after taking the last one.
    public static bool HasArrows(ImpaledPower power, CombatPredictionSimulator simulator) =>
        GetState(power, simulator).Arrows.Count > 0;

    /// <summary>Mirrors <see cref="ImpaledPower.AddArrow"/>.</summary>
    public static void AddArrow(ImpaledPower power, CombatPredictionSimulator simulator, SimArrowSlot arrow)
    {
        GetState(power, simulator).Arrows.Add(arrow);
    }

    /// <summary>Mirrors <see cref="ImpaledPower.RemoveFirstArrow"/>.</summary>
    public static SimArrowSlot RemoveFirstArrow(ImpaledPower power, CombatPredictionSimulator simulator)
    {
        var arrows = GetState(power, simulator).Arrows;
        if (arrows.Count == 0)
        {
            throw new InvalidOperationException("Cannot remove an arrow from an ImpaledPower with no arrows.");
        }

        var arrow = arrows[0];
        arrows.RemoveAt(0);
        return arrow;
    }

    /// <summary>Mirrors <see cref="ImpaledPower.RemoveIfNoArrows"/>.</summary>
    public static void RemoveIfNoArrows(ImpaledPower power, CombatPredictionSimulator simulator)
    {
        if (!HasArrows(power, simulator) && simulator.State.GetPowers(power.Owner).Contains(power))
        {
            simulator.RemovePower(power);
        }
    }

    public static void AfterDamageReceived(ImpaledPower power, AfterDamageReceivedMirrorContext context)
    {
        // Fully blocked hits also count. The card's owner identifies the shooter even when the dealer is a pet.
        if (context.Target != power.Owner ||
            context.Dealer is null ||
            context.Source is not { } source ||
            source.Preview.Owner.Creature != power.Applier ||
            !context.Props.IsPoweredAttack())
        {
            return;
        }

        var state = GetState(power, context.Simulator);
        if (state.Arrows.Count == 0)
        {
            return;
        }

        state.HitCounter--;
        if (state.HitCounter <= 0)
        {
            state.HitCounter = 3;
            context.Simulator.DislodgeArrow(power, source);
            RemoveIfNoArrows(power, context.Simulator);
        }
    }

    public static void AfterDeath(ImpaledPower power, AfterDeathMirrorContext context)
    {
        if (context.Creature == power.Owner && context.State.GetCreature(power.Applier!).IsAlive)
        {
            DislodgeAllArrows(power, context.Simulator, context.Source);
            context.Simulator.RemovePower(power);
        }
    }

    /// <summary>Mirrors <see cref="ImpaledPower.DislodgeAllArrows"/>.</summary>
    public static void DislodgeAllArrows(ImpaledPower power, CombatPredictionSimulator simulator, PredictedCard? source)
    {
        var arrows = GetArrows(power, simulator);
        while (arrows.Count > 0)
        {
            simulator.DislodgeArrow(power, source);
        }
    }

    private static State GetState(ImpaledPower power, CombatPredictionSimulator simulator) =>
        simulator.StateStore.Get(power, () => new State(power, simulator.State));

    private sealed class State(ImpaledPower power, CombatPredictionState combat)
    {
        public List<SimArrowSlot> Arrows { get; } =
            [.. power.Arrows.Select(arrow => combat.GetPlayerCombatState(arrow.owner).GetArrowSlot(arrow))];

        public int HitCounter { get; set; } = power.HitCounter;
    }
}
