using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.UI;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat.Controllers;

/// <summary>Schedules combat prediction refreshes for the lifetime of the combat room.</summary>
internal static class CombatPredictionRefreshController
{
    private const ulong ActionBatchRefreshThresholdMs = 200;

    private static bool _isSubscribed;
    private static bool _isDeferredRefreshScheduled;
    private static ulong? _refreshPendingSinceMs;

    public static void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        CombatManager.Instance.AboutToSwitchToEnemyTurn += OnAboutToSwitchToEnemyTurn;
        CombatManager.Instance.PlayerEndedTurn += OnPlayerEndedTurn;
        CombatManager.Instance.PlayerUnendedTurn += OnPlayerUnendedTurn;
        CombatManager.Instance.CombatEnded += OnCombatEnded;
        CombatManager.Instance.StateTracker.CombatStateChanged += OnCombatStateChanged;
        RunManager.Instance.ActionQueueSet.ActionEnqueued += OnActionEnqueued;
        RunManager.Instance.ActionQueueSet.ActionQueueChanged += OnActionQueueChanged;

        _isSubscribed = true;
        RefreshSafely();
    }

    public static void Unsubscribe()
    {
        if (!_isSubscribed)
        {
            return;
        }

        CombatManager.Instance.AboutToSwitchToEnemyTurn -= OnAboutToSwitchToEnemyTurn;
        CombatManager.Instance.PlayerEndedTurn -= OnPlayerEndedTurn;
        CombatManager.Instance.PlayerUnendedTurn -= OnPlayerUnendedTurn;
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
        CombatManager.Instance.StateTracker.CombatStateChanged -= OnCombatStateChanged;
        RunManager.Instance.ActionQueueSet.ActionEnqueued -= OnActionEnqueued;
        RunManager.Instance.ActionQueueSet.ActionQueueChanged -= OnActionQueueChanged;

        _isSubscribed = false;
        Cleanup();
    }

    public static void OnEndButtonFocus(NEndTurnButton button) =>
        RunSafely(() => CombatPredictionDisplay.SetEndTurnButton(button));

    public static void OnEndButtonUnfocus() =>
        RunSafely(() => CombatPredictionDisplay.SetEndTurnButton(null));

    /// <summary>Applies the new turn-end health-bar mode to the existing predictions.</summary>
    public static void RefreshForEndTurnHealthBarChange()
    {
        RunSafely(CombatPredictionDisplay.RefreshEndTurnDisplay);
        CombatPredictionDisplay.ClearConfirmedPlay();
    }

    public static void RefreshForSettingsChange()
    {
        if (!_isSubscribed)
        {
            return;
        }

        CombatPredictionDisplay.ClearConfirmedPlay();
        RefreshSafely();
    }

    private static void RunSafely(Action refresh)
    {
        try
        {
            refresh();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Combat prediction refresh failed: {ex}");
            ModTelemetry.CaptureException(ex, "end_turn_prediction", "refresh");
        }
    }

    private static void RefreshSafely() => RunSafely(Refresh);

    private static void Refresh()
    {
        if (NCombatRoom.Instance == null || !CombatManager.Instance.IsInProgress ||
            CombatManager.Instance.LiveCombatState is not { } combatState ||
            !combatState.IsPlayerPlayPhase())
        {
            Clear();
            return;
        }

        if (ShouldDeferRefresh())
        {
            _refreshPendingSinceMs ??= Time.GetTicksMsec();
            return;
        }

        _refreshPendingSinceMs = null;
        CombatPredictionController.RefreshCombat(combatState);
    }

    private static void Clear()
    {
        _refreshPendingSinceMs = null;
        try
        {
            CombatPredictionController.Clear();
        }
        finally
        {
            CombatPredictionDisplay.ClearConfirmedPlay();
        }
    }

    private static void Cleanup()
    {
        CardPlayForecastRequest.ClearPendingRequests();
        Clear();
        CombatPredictionDisplay.SetEndTurnButton(null);
    }

    private static bool ShouldDeferRefresh()
    {
        var action = RunManager.Instance.ActionExecutor.CurrentlyRunningAction;
        return action is { State: GameActionState.Executing } && ActionQueueSet.IsGameActionPlayerDriven(action);
    }

    // ActionEnqueued runs before the queue can immediately cancel the play, including a host reply.
    private static void OnActionEnqueued(GameAction action)
    {
        if (action is not PlayCardAction play)
        {
            return;
        }

        try
        {
            if (!LocalContext.IsMe(play.Player))
            {
                return;
            }

            var confirmed = CardPlayForecastRequest.Take(play);
            if (!CombatPredictionDisplay.IsCurrent(confirmed))
            {
                return;
            }

            play.JustBeforeFinished += OnPlayEnded;
            play.BeforeCancelled += OnPlayEnded;

            void OnPlayEnded(GameAction ended)
            {
                ended.JustBeforeFinished -= OnPlayEnded;
                ended.BeforeCancelled -= OnPlayEnded;

                // CombatStateChanged is deferred to the next frame and may arrive after a fast play finishes.
                if (ended.State == GameActionState.Finished && CombatPredictionDisplay.IsCurrent(confirmed))
                {
                    RefreshSafely();
                }

                CombatPredictionDisplay.ClearConfirmedPlay(confirmed);
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Error binding combat card prediction to the queued action: {ex}");
            ModTelemetry.CaptureException(ex, "combat_card_prediction_controller", "on_local_card_played");
        }
    }

    private static void OnActionQueueChanged()
    {
        if (_refreshPendingSinceMs is not { } pendingSince)
        {
            return;
        }

        var state = RunManager.Instance.ActionExecutor.CurrentlyRunningAction?.State;
        if (state == GameActionState.GatheringPlayerChoice)
        {
            RefreshSafely();
            return;
        }

        if (state != GameActionState.Finished)
        {
            return;
        }

        // PopAction notifies us before the executor starts its next action.
        if (Time.GetTicksMsec() - pendingSince >= ActionBatchRefreshThresholdMs)
        {
            RefreshSafely();
            return;
        }

        if (_isDeferredRefreshScheduled)
        {
            return;
        }

        // A short burst can share a refresh once the executor is idle.
        _isDeferredRefreshScheduled = true;
        Callable.From(FlushPendingRefresh).CallDeferred();
    }

    private static void FlushPendingRefresh()
    {
        _isDeferredRefreshScheduled = false;
        if (_isSubscribed && _refreshPendingSinceMs.HasValue)
        {
            RefreshSafely();
        }
    }

    private static void OnAboutToSwitchToEnemyTurn(CombatState _) => Clear();

    private static void OnPlayerEndedTurn(Player _, bool __) => RefreshSafely();

    private static void OnPlayerUnendedTurn(Player _) => RefreshSafely();

    private static void OnCombatEnded(CombatRoom _) => Cleanup();

    private static void OnCombatStateChanged(CombatState _) => RefreshSafely();
}
