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
    private static readonly Dictionary<Type, ChoiceSourceBehavior> ChoiceSourceBehaviors = new()
    {
        [typeof(Abundance)] = new(SetsCardToFreeThisTurn: true),
        [typeof(Discovery)] = new(SetsCardToFreeThisTurn: true),
        [typeof(Quasar)] = new(),
        [typeof(Splash)] = new(SetsCardToFreeThisTurn: true),

        [typeof(AttackPotion)] = new(SetsCardToFreeThisTurn: true),
        [typeof(ColorlessPotion)] = new(SetsCardToFreeThisTurn: true),
        [typeof(PowerPotion)] = new(SetsCardToFreeThisTurn: true),
        [typeof(SkillPotion)] = new(SetsCardToFreeThisTurn: true),

        [typeof(Toolbox)] = new()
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
            Entry.Logger.Warn($"Combat card play prediction failed for {card.Id}: {ex}");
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
    /// <returns>
    /// The completed presentation projection, or <see langword="null"/> when the card cannot be mirrored, its target cannot be
    /// resolved, or the simulated play is invalid.
    /// </returns>
    /// <remarks>Simulation and projection exceptions are intentionally handled by the calling UI injection boundary.</remarks>
    public static CombatPredictionProjection? Predict(CardModel card, Creature? target)
    {
        if (!CombatManager.Instance.IsInProgress ||
            card.Owner.Creature.CombatState is not { } combatState ||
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
            FastForwardChoiceResult(simulator, predictedCard, choiceSimulation);
        }

        var canSimulate = settings.FairModeEnabled && !settings.PredictAllCombatCards
            ? predictedCard.GetPile(simulator.State)?.Type == PileType.Hand && simulator.CanPlay(predictedCard)
            : !predictedCard.GetKeywords(simulator).Contains(CardKeyword.Unplayable);
        if (!canSimulate)
        {
            return null;
        }

        simulator.ManualPlay(predictedCard, target, out var frame);
        return CombatPredictionProjector.Project(simulator.History, frame);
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

    private static void FastForwardChoiceResult(
        CombatPredictionSimulator simulator,
        PredictedCard selectedCard,
        ChoiceSimulationPlan plan)
    {
        // Mirrors the post-selection branches of the supported CardModel.OnPlay, PotionModel.OnUse, and
        // Toolbox.BeforeHandDraw callers. Vanilla mutates the live selected card and adds it to live combat piles;
        // the prediction applies those effects only to its detached card and shadow piles.
        if (plan.Behavior.SetsCardToFreeThisTurn)
        {
            selectedCard.SetToFreeThisTurn();
        }

        simulator.AddGeneratedCardToCombat(
            selectedCard,
            PileType.Hand,
            plan.Creator,
            resultKind: CardGenerationResultKind.Fixed);
    }

    private readonly record struct ChoiceSimulationPlan(Player Creator, ChoiceSourceBehavior Behavior);

    private readonly record struct ChoiceSourceBehavior(bool SetsCardToFreeThisTurn = false);
}
