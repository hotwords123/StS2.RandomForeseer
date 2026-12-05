using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.InCombat;

/// <summary>
/// Represents projected damage grouped by target without carrying display-surface-specific risk state.
/// </summary>
internal sealed class DamagePrediction(IReadOnlyList<DamagePredictionTarget> targets)
{
    public static DamagePrediction Empty { get; } = new([]);

    public IReadOnlyList<DamagePredictionTarget> Targets { get; } = targets;

    public bool HasTargets => Targets.Count > 0;

    public DamagePrediction FollowedBy(DamagePrediction next)
    {
        if (!HasTargets)
        {
            return next;
        }

        if (!next.HasTargets)
        {
            return this;
        }

        var targets = Targets.Concat(next.Targets)
            .GroupBy(target => target.Target)
            .Select(group => new DamagePredictionTarget(group.Key, [.. group.SelectMany(target => target.DamageLines)]));
        return new DamagePrediction([.. targets]);
    }
}

/// <summary>
/// Contains the ordered damage lines projected for one creature.
/// </summary>
internal sealed class DamagePredictionTarget(Creature target, IReadOnlyList<DamagePredictionLine> lines)
{
    public Creature Target { get; } = target;

    public IReadOnlyList<DamagePredictionLine> DamageLines { get; } = lines;

    public decimal TotalDamage => DamageLines.Sum(static line => line.Damage);

    public decimal TotalUnblockedDamage => DamageLines.Sum(static line => line.UnblockedDamage);

    public bool WasTargetKilled => DamageLines.Any(static line => line.WasTargetKilled);
}

/// <summary>
/// Describes projected damage or HP lost to a reduced maximum, with its prediction source.
/// </summary>
internal sealed class DamagePredictionLine
{
    public required decimal Damage { get; init; }
    public required decimal UnblockedDamage { get; init; }
    public required bool WasTargetKilled { get; init; }
    public required CombatSide TurnSide { get; init; }
    public required AbstractModel Source { get; init; }
}
