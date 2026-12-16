using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

internal sealed class ImpaledArrowMirrorContext : CombatMirrorContext
{
    public required ImpaledPower Power { get; init; }

    public required SimArrowSlot Arrow { get; init; }

    public required PredictedCard? Source { get; init; }
}
