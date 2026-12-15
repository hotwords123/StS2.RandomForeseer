using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Data;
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

    private static bool IsDrainingPlayerActions =>
        RunManager.Instance.ActionQueueSynchronizer.CombatState == ActionSynchronizerCombatState.PreEndTurnPhaseOne;

    public static void Subscribe()
    {
        if (_isSubscribed)
        {
            return;
        }

        CombatManager.Instance.PlayerEndedTurn += OnPlayerEndedTurn;
        CombatManager.Instance.PlayerUnendedTurn += OnPlayerUnendedTurn;
        CombatManager.Instance.TurnEnded += OnTurnEnded;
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

        CombatManager.Instance.PlayerEndedTurn -= OnPlayerEndedTurn;
        CombatManager.Instance.PlayerUnendedTurn -= OnPlayerUnendedTurn;
        CombatManager.Instance.TurnEnded -= OnTurnEnded;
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

    /// <summary>Recomputes the turn after all players are ready and the player action queues have drained.</summary>
    public static void OnEndTurnResolutionStarting(CombatTurnState turnState)
    {
        if (!_isSubscribed || turnState != CombatManager.Instance.LiveTurnState || turnState.Ct.IsCancellationRequested)
        {
            return;
        }

        RunSafely(() =>
        {
            if (!CombatPredictionDisplay.ShouldLockEndTurnHealthBars)
            {
                return;
            }

            CombatPredictionController.RefreshForTurnEnd(turnState.State);

            // Releasing an outgoing play redraws the bars from the newly published forecast.
            CombatPredictionDisplay.ClearConfirmedPlay();
            CombatPredictionDisplay.LockEndTurnHealthBars(turnState.State);
        });

        // RitsuLib retains the captured layouts independently of the live preview.
        RunSafely(Clear);
    }

    public static void RefreshForSettingsChange()
    {
        if (!_isSubscribed)
        {
            return;
        }

        CombatPredictionDisplay.ClearEndTurnHealthBars();
        if (IsDrainingPlayerActions)
        {
            // A settings change invalidates the preview that ordinary refreshes preserve in this phase.
            RunSafely(Clear);
            return;
        }

        RefreshSafely();
        RunSafely(CombatPredictionDisplay.ClearConfirmedPlay);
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
        // Keep the last preview until the remaining player actions finish and phase one takes over.
        if (IsDrainingPlayerActions)
        {
            return;
        }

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
        CombatPredictionDisplay.ClearEndTurnHealthBars();
        RunSafely(Clear);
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

                if (ended.State == GameActionState.Finished && CombatPredictionDisplay.IsCurrent(confirmed))
                {
                    // A play that ends the turn hands off directly to phase one, without restoring the pre-play forecast.
                    if (IsDrainingPlayerActions)
                    {
                        return;
                    }

                    // CombatStateChanged is deferred to the next frame and may arrive after a fast play finishes.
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

    private static void OnPlayerEndedTurn(Player _, bool __) => RefreshSafely();

    private static void OnPlayerUnendedTurn(Player _) => RefreshSafely();

    private static void OnTurnEnded(CombatState state)
    {
        // SwitchSides has already selected the next side, including an extra player turn.
        if (state.CurrentSide == CombatSide.Player || !ModData.Settings.EnemyAttackPredictionEnabled)
        {
            CombatPredictionDisplay.ClearEndTurnHealthBars();
        }
    }

    private static void OnCombatEnded(CombatRoom _) => Cleanup();

    private static void OnCombatStateChanged(CombatState _) => RefreshSafely();
}
