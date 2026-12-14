using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.UI;

/// <summary>
/// Renders combat predictions according to the display settings and end-turn button focus.
/// </summary>
internal static class CombatPredictionDisplay
{
    private static CombatActionPredictionProjection? _actionProjection;
    private static CombatPredictionProjection? _endTurnProjection;
    private static NEndTurnButton? _focusedEndTurnButton;

    private static bool IsEndTurnButtonFocused => _focusedEndTurnButton is not null;
    private static bool ShowsEndTurnHealthBar => ShouldShow(ModData.Settings.EndTurnHealthBarForecastDisplayMode);
    private static bool ShowsEndTurnIndicator => ShouldShow(ModData.Settings.EndTurnDamageIndicatorDisplayMode);

    /// <summary>Renders the active interaction alongside the independent end-turn prediction.</summary>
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
        return ShowsEndTurnIndicator && damage.HasDamageEntries ||
               ShowsEndTurnHealthBar && !damage.IsEmpty;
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

    /// <summary>
    /// Publishes the active preview with its own turn-end continuation, or the independent end-turn forecast
    /// when there is no active preview.
    /// </summary>
    private static void RefreshDamage()
    {
        var action = _actionProjection?.Action.GetDamageProjection();
        var turnEnd = _actionProjection is null
            ? _endTurnProjection?.GetDamageProjection()
            : _actionProjection.TurnEnd;
        ShowDamageIndicators(action, turnEnd);

        var turnEndBar = ShowsEndTurnHealthBar ? turnEnd?.DamagePrediction : null;
        DamagePredictionHealthBarForecast.Set(action?.DamagePrediction, turnEndBar);
    }

    /// <summary>Renders damage indicators and updates the corresponding creature hover tips.</summary>
    /// <param name="action">Damage from the active card or potion preview, if any.</param>
    /// <param name="turnEnd">The continuation of that preview, or the independent forecast when no action is active.</param>
    private static void ShowDamageIndicators(DamageProjection? action, DamageProjection? turnEnd)
    {
        if (action != null)
        {
            EndTurnPredictionCreatureHoverTips.Clear();
            CombatPredictionOverlay.Show(action, ShowsEndTurnIndicator ? turnEnd : null);
        }
        else if (turnEnd != null)
        {
            EndTurnPredictionCreatureHoverTips.Set(turnEnd.DamagePrediction, turnEnd.Risk);
            if (ShowsEndTurnIndicator)
            {
                CombatPredictionOverlay.Show(
                    IsEndTurnButtonFocused ? turnEnd : null,
                    IsEndTurnButtonFocused ? null : turnEnd);
            }
            else
            {
                CombatPredictionOverlay.Clear();
            }
        }
        else
        {
            EndTurnPredictionCreatureHoverTips.Clear();
            CombatPredictionOverlay.Clear();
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
