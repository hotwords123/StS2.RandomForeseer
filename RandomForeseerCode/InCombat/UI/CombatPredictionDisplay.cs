using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.UI;

/// <summary>
/// Selects which prediction to show on each shared combat UI surface.
/// </summary>
internal static class CombatPredictionDisplay
{
    private static CombatActionPredictionProjection? _actionProjection;
    private static CombatPredictionProjection? _endTurnProjection;
    private static NEndTurnButton? _focusedEndTurnButton;

    public static void SetPredictions(CombatActionPredictionProjection? action, CombatPredictionProjection? endTurn)
    {
        var actionChanged = !ReferenceEquals(_actionProjection, action);
        var endTurnChanged = !ReferenceEquals(_endTurnProjection, endTurn);
        if (!actionChanged && !endTurnChanged)
        {
            return;
        }

        _actionProjection = action;
        _endTurnProjection = endTurn;
        RefreshCardHighlights();
        if (actionChanged || action == null)
        {
            RefreshDamage();
        }

        if (endTurnChanged)
        {
            RefreshButtonTips();
        }
    }

    public static void SetEndTurnButton(NEndTurnButton? focusedButton)
    {
        _focusedEndTurnButton = focusedButton;
        RefreshEndTurnDisplay();
    }

    public static void RefreshEndTurnDisplay()
    {
        RefreshCardHighlights();
        RefreshDamage();
        RefreshButtonTips();
    }

    private static void RefreshButtonTips()
    {
        if (_focusedEndTurnButton is { } button && _endTurnProjection?.HoverTips is { Count: > 0 } tips)
        {
            EndTurnButtonHoverTips.Show(button, tips);
        }
        else
        {
            EndTurnButtonHoverTips.Clear();
        }
    }

    private static void RefreshCardHighlights()
    {
        var actionCards = _actionProjection?.Action.CardHighlights;
        var endTurnCards = ShouldShow(ModData.Settings.EndTurnCardHighlightDisplayMode)
            ? _endTurnProjection?.CardHighlights
            : null;

        if (actionCards is not { Count: > 0 } && endTurnCards is not { Count: > 0 })
        {
            CombatPredictionCardHighlight.Clear();
            return;
        }

        var handCards = LocalContext.GetMe(CombatManager.Instance.LiveCombatState)?.PlayerCombatState?.Hand.Cards;
        if (handCards is not { Count: > 0 })
        {
            CombatPredictionCardHighlight.Clear();
            return;
        }

        var highlights = actionCards?.Where(pair => handCards.Contains(pair.Key)).ToDictionary();
        if (highlights is not { Count: > 0 })
        {
            highlights = endTurnCards?.Where(pair => handCards.Contains(pair.Key)).ToDictionary();
        }

        if (highlights is { Count: > 0 })
        {
            CombatPredictionCardHighlight.Show(highlights);
        }
        else
        {
            CombatPredictionCardHighlight.Clear();
        }
    }

    private static void RefreshDamage()
    {
        if (_actionProjection is { } action)
        {
            RefreshActionDamage(action);
        }
        else if (_endTurnProjection is { } endTurn)
        {
            RefreshEndTurnDamage(endTurn);
        }
        else
        {
            EndTurnPredictionCreatureHoverTips.Clear();
            CombatPredictionOverlay.Clear();
            DamagePredictionHealthBarForecast.Clear();
        }
    }

    private static void RefreshActionDamage(CombatActionPredictionProjection projection)
    {
        var (action, turnEnd) = projection;
        var healthBar = turnEnd is not null
            ? action.DamagePrediction.FollowedBy(turnEnd.DamagePrediction)
            : action.DamagePrediction;

        EndTurnPredictionCreatureHoverTips.Clear();
        CombatPredictionOverlay.Show(action.GetDamageProjection(), turnEnd);
        DamagePredictionHealthBarForecast.Set(healthBar);
    }

    private static void RefreshEndTurnDamage(CombatPredictionProjection projection)
    {
        var settings = ModData.Settings;
        EndTurnPredictionCreatureHoverTips.Set(projection.DamagePrediction, projection.Risk);
        if (ShouldShow(settings.EndTurnDamageIndicatorDisplayMode))
        {
            var focused = _focusedEndTurnButton is not null;
            var damage = projection.GetDamageProjection();

            CombatPredictionOverlay.Show(focused ? damage : null, focused ? null : damage);
        }
        else
        {
            CombatPredictionOverlay.Clear();
        }

        if (ShouldShow(settings.EndTurnHealthBarForecastDisplayMode))
        {
            DamagePredictionHealthBarForecast.Set(projection.DamagePrediction);
        }
        else
        {
            DamagePredictionHealthBarForecast.Clear();
        }
    }

    private static bool ShouldShow(EndTurnPredictionDisplayMode displayMode)
    {
        return displayMode switch
        {
            EndTurnPredictionDisplayMode.ButtonHover => _focusedEndTurnButton != null,
            EndTurnPredictionDisplayMode.Always => true,
            _ => false
        };
    }
}
