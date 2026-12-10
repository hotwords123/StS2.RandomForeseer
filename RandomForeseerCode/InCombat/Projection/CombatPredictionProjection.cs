using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Simulation;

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

internal sealed record CombatActionPredictionProjection(
    CombatPredictionProjection Action,
    DamageProjection? TurnEnd = null)
{
    public IReadOnlyList<IHoverTip> HoverTips => Action.HoverTips;
}

internal sealed record CardHighlight(IReadOnlyList<AbstractModel> Sources);

internal sealed record DamageProjection(DamagePrediction DamagePrediction, CombatPredictionRisk Risk);

/// <summary>
/// Represents projected damage grouped by target without carrying display-surface-specific risk state.
/// </summary>
internal sealed class DamagePrediction(IReadOnlyDictionary<Creature, TargetDamagePrediction> byTarget)
{
    public IReadOnlyDictionary<Creature, TargetDamagePrediction> ByTarget { get; } = byTarget;

    public bool IsEmpty => ByTarget.Count == 0;

    public bool HasDamageEntries => ByTarget.Values.Any(static target => target.HasEntries);
}

/// <summary>
/// Contains the ordered damage entries projected for one target, along with the doom amount if any.
/// </summary>
internal sealed class TargetDamagePrediction(
    IReadOnlyList<DamagePredictionEntry> entries,
    bool wasTargetKilled,
    int? doomAmount)
{
    public IReadOnlyList<DamagePredictionEntry> Entries { get; } = entries;

    public bool WasTargetKilled { get; } = wasTargetKilled;

    public int? DoomAmount { get; } = doomAmount;

    public bool HasEntries => Entries.Count > 0;

    public bool HasDamageEffects => Entries.Any(static entry => entry.IsDamageLike || entry.IsSkippedByStun);

    public decimal TotalDamage => Entries
        .Where(static entry => entry.IsDamageLike)
        .Sum(static entry => entry.Damage);

    public decimal TotalUnblockedDamage => Entries
        .Where(static entry => entry.IsDamageLike)
        .Sum(static entry => entry.UnblockedDamage);
}

/// <summary>
/// Describes projected damage, HP lost to a reduced maximum, or a direct kill, with its prediction source.
/// </summary>
internal sealed class DamagePredictionEntry
{
    public required DamagePredictionEntryType Type { get; init; }
    public required decimal Damage { get; init; }
    public required decimal UnblockedDamage { get; init; }
    public required CombatSide TurnSide { get; init; }
    public required CombatPredictionPhase TurnPhase { get; init; }
    public required AbstractModel Source { get; init; }

    public bool IsDamageLike => Type is DamagePredictionEntryType.Damage or DamagePredictionEntryType.HpClamp;
    public bool IsKillEffect => Type == DamagePredictionEntryType.Kill;
    public bool IsSkippedByStun => Type == DamagePredictionEntryType.AttackSkippedByStun;
}

internal enum DamagePredictionEntryType
{
    Damage,
    HpClamp,
    Kill,
    AttackSkippedByStun
}
