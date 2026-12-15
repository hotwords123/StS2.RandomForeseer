using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat.UI;

/// <summary>
/// Renders combat predictions according to the display settings and end-turn button focus.
/// </summary>
internal static class CombatPredictionDisplay
{
    private static CombatActionPredictionProjection? _actionProjection;
    private static CombatPredictionProjection? _endTurnProjection;
    private static ConfirmedPlay? _confirmedPlay;
    private static DamagePredictionHealthBarLocks? _resolvingTurnBars;
    private static NEndTurnButton? _focusedEndTurnButton;

    private static bool IsEndTurnButtonFocused => _focusedEndTurnButton is not null;
    private static bool ShowsEndTurnHealthBar => ShouldShow(ModData.Settings.EndTurnHealthBarForecastDisplayMode);
    private static bool ShowsEndTurnIndicator => ShouldShow(ModData.Settings.EndTurnDamageIndicatorDisplayMode);

    /// <summary>Only always-visible forecasts persist after the end-turn button loses focus.</summary>
    public static bool ShouldLockEndTurnHealthBars =>
        ModData.Settings.CombatDamagePredictionEnabled &&
        ModData.Settings.EndTurnHealthBarForecastDisplayMode == EndTurnPredictionDisplayMode.Always;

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
        if (actionChanged || (action == null && _confirmedPlay == null))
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

    /// <summary>Applies the new health-bar mode without restoring a retained forecast first.</summary>
    public static void RefreshForEndTurnHealthBarChange()
    {
        ClearEndTurnHealthBars();
        RestoreLiveDamage();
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

    /// <summary>Retains the current preview before the card interaction ends, even when all damage is blocked.</summary>
    public static ConfirmedPlay? ConfirmPlay()
    {
        if (_actionProjection is null || !ModData.Settings.CombatDamagePredictionEnabled ||
            CombatManager.Instance.LiveCombatState is not { } combatState)
        {
            return null;
        }

        _confirmedPlay = new ConfirmedPlay(_actionProjection.TurnEnd, combatState);
        return _confirmedPlay;
    }

    /// <summary>Whether a pending or queued play still owns the visible forecast.</summary>
    public static bool IsCurrent(ConfirmedPlay? play) => play != null && play == _confirmedPlay;

    /// <summary>Replaces a retained play with the latest published forecast, if any.</summary>
    public static void ClearConfirmedPlay()
    {
        if (_confirmedPlay != null)
        {
            RestoreLiveDamage();
        }
    }

    /// <summary>Restores the latest passive forecast only if the given play still owns the display.</summary>
    public static void ClearConfirmedPlay(ConfirmedPlay? play)
    {
        if (!IsCurrent(play))
        {
            return;
        }

        try
        {
            RestoreLiveDamage();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Error restoring turn-end damage prediction: {ex}");
            ModTelemetry.CaptureException(ex, "combat_prediction_display", "restore_damage_prediction");
        }
    }

    private static void RestoreLiveDamage()
    {
        using var previous = DetachConfirmedPlay();
        RefreshDamage();
    }

    // Disposing the old layouts redraws the bars. Keep them alive until the replacement is published.
    private static ConfirmedPlay? DetachConfirmedPlay()
    {
        var previous = _confirmedPlay;
        _confirmedPlay = null;
        return previous;
    }

    /// <summary>Captures the displayed turn-end layout before the first turn-end effect resolves.</summary>
    public static void LockEndTurnHealthBars(CombatState state)
    {
        if (_endTurnProjection?.DamagePrediction is { IsEmpty: false })
        {
            _resolvingTurnBars = new DamagePredictionHealthBarLocks(state);
        }
    }

    /// <summary>Releases the captured layouts at the end of the predicted side's turn.</summary>
    public static void ClearEndTurnHealthBars()
    {
        _resolvingTurnBars?.Dispose();
        _resolvingTurnBars = null;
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
    /// An active preview takes precedence over a confirmed play, then the independent turn-end forecast.
    /// </summary>
    private static void RefreshDamage()
    {
        var action = _actionProjection?.Action.GetDamageProjection();
        var turnEnd = _actionProjection is null
            ? _endTurnProjection?.GetDamageProjection()
            : _actionProjection.TurnEnd;

        // A preview that prevents all damage still takes over from the confirmed play.
        var activePreview = action is not null ||
                            (IsEndTurnButtonFocused && turnEnd is not null &&
                             (ShowsEndTurnHealthBar || ShowsEndTurnIndicator));
        using var previous = activePreview ? DetachConfirmedPlay() : null;
        if (_confirmedPlay is { } confirmed)
        {
            // A missing continuation must not fall back to the forecast from before the play.
            turnEnd = confirmed.TurnEnd;
        }

        ShowDamageIndicators(action, turnEnd);

        var turnEndBar = ShowsEndTurnHealthBar ? turnEnd?.DamagePrediction : null;
        DamagePredictionHealthBarForecast.Set(action?.DamagePrediction, turnEndBar);
    }

    /// <summary>Renders damage indicators and updates the corresponding creature hover tips.</summary>
    /// <param name="action">Damage from the active card or potion preview, if any.</param>
    /// <param name="turnEnd">The active or confirmed play's continuation, or the independent turn-end forecast.</param>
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

/// <summary>Retains the post-play forecast for the indicators and the original layouts for the health bars.</summary>
internal sealed class ConfirmedPlay(DamageProjection? turnEnd, CombatState combatState) : IDisposable
{
    private readonly DamagePredictionHealthBarLocks _bars = new(combatState);

    public DamageProjection? TurnEnd { get; } = turnEnd;

    public void Dispose() => _bars.Dispose();
}
