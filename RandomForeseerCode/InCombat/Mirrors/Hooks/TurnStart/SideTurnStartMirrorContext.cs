using MegaCrit.Sts2.Core.Entities.Creatures;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnStart;

internal sealed class SideTurnStartMirrorContext : CombatMirrorContext
{
    public required IReadOnlyList<Creature> Participants { get; init; }
}
