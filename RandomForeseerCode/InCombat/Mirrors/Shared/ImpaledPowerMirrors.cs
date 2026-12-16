using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

/// <summary>Mirrors <see cref="ImpaledPower"/>.</summary>
internal static class ImpaledPowerMirrors
{
    /// <summary>Mirrors <see cref="ImpaledPower.Arrows"/>.</summary>
    public static IReadOnlyList<SimArrowSlot> GetArrows(ImpaledPower power, CombatPredictionSimulator simulator) =>
        GetState(power, simulator).Arrows;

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
        if (GetArrows(power, simulator).Count == 0 && simulator.State.GetPowers(power.Owner).Contains(power))
        {
            simulator.RemovePower(power);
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
