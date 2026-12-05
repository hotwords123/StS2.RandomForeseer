using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;

namespace RandomForeseer.InCombat;

/// <summary>
/// Selects which prediction to show on each shared combat UI surface.
/// </summary>
internal static class CombatPredictionProjectionController
{
    private static CombatPredictionProjection? _actionProjection;
    private static CombatPredictionProjection? _endTurnProjection;
    private static NEndTurnButton? _focusedEndTurnButton;

    public static void SetPredictions(CombatPredictionProjection? action, CombatPredictionProjection? endTurn)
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
        var actionCards = _actionProjection?.CardHighlights;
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
        var action = _actionProjection;
        var settings = ModData.Settings;
        var indicator = action ?? (ShouldShow(settings.EndTurnDamageIndicatorDisplayMode) ? _endTurnProjection : null);
        var healthBarTurnEnd = action switch
        {
            CombatPredictionProjectionWithTurnEnd continued => continued.TurnEndDamage.DamagePrediction,
            null when ShouldShow(settings.EndTurnHealthBarForecastDisplayMode) => _endTurnProjection?.DamagePrediction,
            _ => null
        };
        var immediate = action?.DamagePrediction ?? DamagePrediction.Empty;
        var healthBar = healthBarTurnEnd == null ? immediate : immediate.FollowedBy(healthBarTurnEnd);

        if (action == null && _endTurnProjection != null)
        {
            EndTurnPredictionCreatureHoverTips.Set(_endTurnProjection.DamagePrediction, _endTurnProjection.Risk);
        }
        else
        {
            EndTurnPredictionCreatureHoverTips.Clear();
        }

        if (indicator is { DamagePrediction.HasTargets: true })
        {
            CombatPredictionOverlay.Show(
                indicator.DamagePrediction,
                indicator.Risk,
                action == null ? EndTurnPredictionCreatureHoverTips.GetHoverTips : null);
        }
        else
        {
            CombatPredictionOverlay.Clear();
        }

        if (healthBar.HasTargets)
        {
            DamagePredictionHealthBarForecast.Set(healthBar);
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
