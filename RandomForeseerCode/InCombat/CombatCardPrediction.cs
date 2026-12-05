using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat;

/// <summary>
/// Provides the single simulation facade used by combat-card HoverTips and target-aware UI surfaces.
/// </summary>
internal static class CombatCardPrediction
{
    private static readonly Dictionary<Type, Action<PredictedCard>?> ChoiceSourceBehaviors = new()
    {
        [typeof(Abundance)] = SetToFreeThisTurn,
        [typeof(Discovery)] = SetToFreeThisTurn,
        [typeof(Quasar)] = null,
        [typeof(Splash)] = SetToFreeThisTurn,

        [typeof(AttackPotion)] = SetToFreeThisTurn,
        [typeof(ColorlessPotion)] = SetToFreeThisTurn,
        [typeof(PowerPotion)] = SetToFreeThisTurn,
        [typeof(SkillPotion)] = SetToFreeThisTurn,

        [typeof(Toolbox)] = null
    };

    /// <summary>Builds untargeted card-play tips when there is no matching interaction session.</summary>
    public static IReadOnlyList<IHoverTip> GetHoverTips(CardModel card)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.CardPlayPredictionEnabled)
        {
            return [];
        }

        try
        {
            return Predict(card, target: null)?.HoverTips ?? [];
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"Combat card play prediction failed for {card.Id}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_card_prediction",
                "build_play_hover_tips",
                TelemetryContext.ForModel(card));
            return [];
        }
    }

    /// <summary>
    /// Simulates one card play and projects every enabled card-play prediction feature from the same history.
    /// </summary>
    /// <param name="card">The live mutable card whose original identity anchors the prediction trace.</param>
    /// <param name="target">The selected target, or <see langword="null"/> when the card can resolve one automatically.</param>
    /// <param name="includeTurnEnd">Whether to continue through turn end. Currently only damage is projected from this continuation.</param>
    /// <returns>
    /// The completed presentation projection, or <see langword="null"/> when the card cannot be mirrored, its target cannot be
    /// resolved, or the simulated play is invalid.
    /// </returns>
    public static CombatPredictionProjection? Predict(
        CardModel card,
        Creature? target,
        bool includeTurnEnd = false)
    {
        if (!CombatManager.Instance.IsInProgress ||
            card is not { Owner.Creature.CombatState: CombatState combatState } ||
            !CompatibilityUtils.IsPredictionAllowedForType(card.GetType()) ||
            !TryResolveTarget(card, ref target))
        {
            return null;
        }

        var settings = ModData.Settings;
        var hasChoiceSimulation = TryGetChoiceSimulationPlan(card, out var choiceSimulation);
        if (!settings.PredictAllCombatCards && !hasChoiceSimulation && card.Pile?.Type != PileType.Hand)
        {
            return null;
        }

        using var session = new CombatPredictionSession(combatState);
        var simulator = session.Simulator;
        var predictedCard = simulator.State.FindCard(card) ?? new PredictedCard(card);

        if (hasChoiceSimulation)
        {
            // Mirrors the post-selection branches of the supported CardModel.OnPlay, PotionModel.OnUse, and
            // Toolbox.BeforeHandDraw callers.
            choiceSimulation.BeforeAdd?.Invoke(predictedCard);

            simulator.AddGeneratedCardToCombat(
                predictedCard,
                PileType.Hand,
                choiceSimulation.Creator,
                resultKind: CardGenerationResultKind.Fixed);
        }

        var canSimulate = settings.FairModeEnabled && !settings.PredictAllCombatCards
            ? predictedCard.GetPile(simulator.State)?.Type == PileType.Hand && simulator.CanPlay(predictedCard)
            : !predictedCard.GetKeywords(simulator).Contains(CardKeyword.Unplayable);
        if (!canSimulate)
        {
            return null;
        }

        simulator.ManualPlay(predictedCard, target, out var frame);
        var projection = CombatPredictionProjector.Project(simulator.History, frame);

        if (!includeTurnEnd || projection.IsTruncated || simulator.IsOverOrEnding ||
            !settings.EndTurnPredictionEnabled || !settings.CombatDamagePredictionEnabled)
        {
            return projection;
        }

        try
        {
            var startIndex = simulator.History.Entries.Count;
            EndTurnPrediction.Simulate(simulator, predictedCard.Preview.Owner);

            return new CombatPredictionProjectionWithTurnEnd(
                projection,
                CombatPredictionProjector.ProjectTurnEndDamage(simulator.History, startIndex));
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"End-turn continuation failed after {predictedCard.Original.Id}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_card_prediction",
                "end_turn_continuation",
                TelemetryContext.ForModel(predictedCard.Original));
            return projection;
        }
    }

    /// <summary>
    /// Attempts to resolve a target for the given card.
    /// If a target is provided, returns whether it is valid without replacing it.
    /// If no target is required, returns true. Otherwise, uses the first valid manual target when one exists.
    /// Returns false if no valid target can be resolved.
    /// </summary>
    private static bool TryResolveTarget(CardModel card, ref Creature? target)
    {
        if (card.IsValidTarget(target))
        {
            return true;
        }

        if (target is not null || card.GetValidTargets() is not [var firstTarget, ..])
        {
            return false;
        }

        target = firstTarget;
        return true;
    }

    private static bool TryGetChoiceSimulationPlan(CardModel card, out ChoiceSimulationPlan plan)
    {
        plan = default;
        if (!ChooseACardPredictionContext.TryGet(card, out var source) ||
            !ChoiceSourceBehaviors.TryGetValue(source.GetType(), out var behavior))
        {
            return false;
        }

        var creator = source switch
        {
            CardModel sourceCard => sourceCard.Owner,
            PotionModel sourcePotion => sourcePotion.Owner,
            RelicModel sourceRelic => sourceRelic.Owner,
            _ => null
        };
        if (creator is null)
        {
            return false;
        }

        plan = new ChoiceSimulationPlan(creator, behavior);
        return true;
    }

    private static void SetToFreeThisTurn(PredictedCard card) => card.SetToFreeThisTurn();

    private readonly record struct ChoiceSimulationPlan(Player Creator, Action<PredictedCard>? BeforeAdd);
}
