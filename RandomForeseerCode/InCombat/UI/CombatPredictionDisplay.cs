using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.HoverTips;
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
            RefreshButtonGlow();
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
        RefreshButtonGlow();
        RefreshButtonTips();
    }

    public static IReadOnlyList<IHoverTip> GetActionHoverTips(CombatActionPredictionProjection? projection)
    {
        if (projection == null)
        {
            return [];
        }

        var (action, turnEnd) = projection;
        return turnEnd != null && ShowsTurnEndDamage(turnEnd.DamagePrediction)
            ? action.BuildHoverTips(turnEnd.Risk)
            : action.HoverTips;
    }

    private static bool ShowsTurnEndDamage(DamagePrediction damage)
    {
        var settings = ModData.Settings;
        return ShouldShow(settings.EndTurnDamageIndicatorDisplayMode) && damage.HasDamageEntries ||
               ShouldShow(settings.EndTurnHealthBarForecastDisplayMode) && !damage.IsEmpty;
    }

    private static void RefreshButtonGlow()
    {
        var showGlow =
            _endTurnProjection is { DamagePrediction: var damage } &&
            ModData.Settings.EndTurnLethalGlowEnabled &&
            LocalContext.GetMe(CombatManager.Instance.LiveCombatState) is { } player &&
            player.Creature.IsAlive &&
            damage.ByTarget.GetValueOrDefault(player.Creature) is { WasTargetKilled: true } &&
            CombatManager.Instance.IsPartOfPlayerTurn(player) &&
            !CombatManager.Instance.IsPlayerReadyToEndTurn(player);
        EndTurnButtonLethalGlow.SetVisible(showGlow);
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
        var settings = ModData.Settings;
        var (action, turnEnd) = projection;

        EndTurnPredictionCreatureHoverTips.Clear();
        CombatPredictionOverlay.Show(
            action.GetDamageProjection(),
            ShouldShow(settings.EndTurnDamageIndicatorDisplayMode) ? turnEnd : null);
        DamagePredictionHealthBarForecast.Set(
            action.DamagePrediction,
            ShouldShow(settings.EndTurnHealthBarForecastDisplayMode) ? turnEnd?.DamagePrediction : null);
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
            DamagePredictionHealthBarForecast.Set(null, projection.DamagePrediction);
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
