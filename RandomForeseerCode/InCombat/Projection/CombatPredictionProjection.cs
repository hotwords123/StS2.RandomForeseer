using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Projection;

/// <summary>
/// Contains the presentation payload produced from one unified combat-action simulation.
/// </summary>
internal sealed class CombatPredictionProjection
{
    /// <summary>Ordered prediction tips before the game separates text and card containers.</summary>
    public required IReadOnlyList<IHoverTip> HoverTips { get; init; }

    /// <summary>Projected damage grouped by target.</summary>
    public required DamagePrediction DamagePrediction { get; init; }

    /// <summary>Selected original cards mapped to their direct effect sources, deduplicated by model ID.</summary>
    public required IReadOnlyDictionary<CardModel, CardHighlight> CardHighlights { get; init; }

    /// <summary>Shared risk accumulated through the completion boundaries of accepted results.</summary>
    public required IPredictionRisk Risk { get; init; }

    public required bool IsTruncated { get; init; }

    public DamageProjection GetDamageProjection() => new(DamagePrediction, Risk);
}

internal sealed class CombatActionPredictionProjection(
    CombatPredictionProjection action,
    DamageProjection? turnEnd = null)
{
    public CombatPredictionProjection Action { get; } = action;

    public DamageProjection? TurnEnd { get; } = turnEnd;

    public IReadOnlyList<IHoverTip> HoverTips => Action.HoverTips;

    public void Deconstruct(out CombatPredictionProjection action, out DamageProjection? turnEnd)
    {
        action = Action;
        turnEnd = TurnEnd;
    }
}

internal sealed record CardHighlight(IReadOnlyList<AbstractModel> Sources);

internal sealed record DamageProjection(DamagePrediction DamagePrediction, IPredictionRisk Risk);

/// <summary>
/// Represents projected damage grouped by target without carrying display-surface-specific risk state.
/// </summary>
internal sealed class DamagePrediction(IReadOnlyList<DamagePredictionTarget> targets)
{
    public static DamagePrediction Empty { get; } = new([]);

    public IReadOnlyList<DamagePredictionTarget> Targets { get; } = targets;

    public bool IsEmpty => Targets.Count == 0;

    public bool HasDamage => Targets.Any(static target => target.DamageLines.Count > 0);

    public DamagePrediction FollowedBy(DamagePrediction next)
    {
        if (IsEmpty)
        {
            return next;
        }

        if (next.IsEmpty)
        {
            return this;
        }

        var targets = Targets.Concat(next.Targets)
            .GroupBy(target => target.Target)
            .Select(group => new DamagePredictionTarget(
                group.Key,
                [.. group.SelectMany(target => target.DamageLines)],
                group.Select(target => target.DoomAmount).LastOrDefault(amount => amount != null)));
        return new DamagePrediction([.. targets]);
    }
}

/// <summary>
/// Contains the ordered damage lines projected for one creature.
/// </summary>
internal sealed class DamagePredictionTarget(
    Creature target,
    IReadOnlyList<DamagePredictionLine> lines,
    int? doomAmount)
{
    public Creature Target { get; } = target;

    public IReadOnlyList<DamagePredictionLine> DamageLines { get; } = lines;

    public int? DoomAmount { get; } = doomAmount;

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
