using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.InCombat;

/// <summary>
/// Represents projected damage grouped by target without carrying display-surface-specific risk state.
/// </summary>
internal sealed record DamagePrediction(IReadOnlyList<DamagePredictionTarget> Targets)
{
    public static DamagePrediction Empty { get; } = new([]);

    public bool HasTargets => Targets.Count > 0;
}

/// <summary>
/// Contains the ordered damage lines projected for one creature.
/// </summary>
internal sealed record DamagePredictionTarget(
    Creature Target,
    IReadOnlyList<DamagePredictionLine> DamageLines)
{
    public decimal TotalDamage => DamageLines.Sum(static line => line.Damage);

    public decimal TotalUnblockedDamage => DamageLines.Sum(static line => line.UnblockedDamage);

    public bool WasTargetKilled => DamageLines.Any(static line => line.WasTargetKilled);
}

/// <summary>
/// Describes projected damage or HP lost to a reduced maximum, with its prediction source.
/// </summary>
internal sealed record DamagePredictionLine(
    decimal Damage,
    decimal UnblockedDamage,
    bool WasTargetKilled,
    CombatSide TurnSide,
    AbstractModel Source);
