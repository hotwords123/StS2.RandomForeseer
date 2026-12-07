using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Potions.OnUse;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat;

/// <summary>Provides the unified simulation facade for in-combat potion prediction.</summary>
internal static class CombatPotionPrediction
{
    /// <summary>Builds or reuses combat prediction HoverTips for one live mutable potion.</summary>
    /// <remarks>
    /// An active controller-managed potion session returns its existing projection without repeating simulation. Calls
    /// outside a managed interaction fall back to one local simulation, with failures contained at this HoverTip boundary.
    /// </remarks>
    public static IReadOnlyList<IHoverTip> GetHoverTips(PotionModel potion)
    {
        try
        {
            return Predict(potion, target: null)?.HoverTips ?? [];
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"Combat potion prediction failed for {potion.Id}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_potion_prediction",
                "build_hover_tips",
                TelemetryContext.ForModel(potion));
            return [];
        }
    }

    /// <summary>Simulates one potion use and projects every enabled result from the same history.</summary>
    /// <param name="potion">The live mutable potion whose exact identity anchors the prediction trace.</param>
    /// <param name="target">The explicit target, or <see langword="null"/> when the potion can resolve its owner.</param>
    /// <param name="includeTurnEnd">Whether to also project damage after ending the turn.</param>
    /// <returns>
    /// The completed projection, or <see langword="null"/> when the potion cannot be mirrored, the source has no live combat,
    /// the explicit target belongs to another combat, or target validation fails.
    /// </returns>
    /// <remarks>Target-aware adapters catch failures through their shared combat prediction interaction session.</remarks>
    public static CombatActionPredictionProjection? Predict(
        PotionModel potion,
        Creature? target,
        bool includeTurnEnd = false)
    {
        if (!CombatManager.Instance.IsInProgress ||
            potion.Owner.Creature.CombatState is not CombatState combatState ||
            (target is not null && target.CombatState != combatState) ||
            !PotionOnUseMirrors.CanMirror(potion))
        {
            return null;
        }

        using var session = new CombatPredictionSession(combatState);
        var simulator = session.Simulator;
        if (!simulator.ManualUse(potion, target, out var frame))
        {
            return null;
        }

        var projection = CombatPredictionProjector.Project(simulator.History, frame);
        if (!includeTurnEnd || projection.Risk.HasReason(PredictionRiskReason.PredictionTruncated) ||
            simulator.History.Entries.Any(entry =>
                entry is CombatPredictionRiskEntry { Reason: PredictionRiskReason.UnresolvedPlayerChoice }))
        {
            return new CombatActionPredictionProjection(projection);
        }

        try
        {
            var turnEnd = EndTurnPrediction.ContinueAfterAction(simulator);
            return new CombatActionPredictionProjection(projection, turnEnd);
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"End-turn continuation failed after {potion.Id}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_potion_prediction",
                "end_turn_continuation",
                TelemetryContext.ForModel(potion));
            return new CombatActionPredictionProjection(projection);
        }
    }
}
