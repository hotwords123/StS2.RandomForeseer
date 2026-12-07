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
    /// <summary>Causal hover tip for the prediction, if any.</summary>
    public required IHoverTip? CausalTip { get; init; }

    /// <summary>Projected hover tips for the prediction.</summary>
    public required IReadOnlyList<IHoverTip> EffectTips { get; init; }

    /// <summary>Projected damage grouped by target.</summary>
    public required DamagePrediction DamagePrediction { get; init; }

    /// <summary>Selected original cards mapped to their direct effect sources, deduplicated by model ID.</summary>
    public required IReadOnlyDictionary<CardModel, CardHighlight> CardHighlights { get; init; }

    /// <summary>Shared risk accumulated through the completion boundaries of accepted results.</summary>
    public required CombatPredictionRisk Risk { get; init; }

    /// <summary>Combined hover tips for the prediction, including causal, effect, and risk tips.</summary>
    public IReadOnlyList<IHoverTip> HoverTips => field ??= BuildHoverTips(Risk);

    public DamageProjection GetDamageProjection() => new(DamagePrediction, Risk);

    public IReadOnlyList<IHoverTip> BuildHoverTips(IPredictionRisk risk)
    {
        var tips = EffectTips.Concat(risk.ToHoverTips());
        if (CausalTip != null)
        {
            tips = tips.Prepend(CausalTip);
        }

        return [.. tips];
    }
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

internal sealed record DamageProjection(DamagePrediction DamagePrediction, CombatPredictionRisk Risk);

/// <summary>
/// Represents projected damage grouped by target without carrying display-surface-specific risk state.
/// </summary>
internal sealed class DamagePrediction(IReadOnlyList<DamagePredictionTarget> targets)
{
    public IReadOnlyList<DamagePredictionTarget> Targets { get; } = targets;

    public bool IsEmpty => Targets.Count == 0;

    public bool HasDamage => Targets.Any(static target => target.DamageLines.Count > 0);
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
