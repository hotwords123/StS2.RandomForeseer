using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Actions;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.Settings;
using RandomForeseer.Telemetry;
using STS2RitsuLib.Settings;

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
        RunManager.Instance.ActionQueueSet.ActionQueueChanged += OnActionQueueChanged;
        ModSettingsBindingWriteEvents.ValueWritten += OnSettingsValueWritten;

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
        RunManager.Instance.ActionQueueSet.ActionQueueChanged -= OnActionQueueChanged;
        ModSettingsBindingWriteEvents.ValueWritten -= OnSettingsValueWritten;

        _isSubscribed = false;
        Cleanup();
    }

    public static void OnEndButtonFocus(NEndTurnButton button) =>
        RunSafely(() => CombatPredictionProjectionController.SetEndTurnButton(button));

    public static void OnEndButtonUnfocus() =>
        RunSafely(() => CombatPredictionProjectionController.SetEndTurnButton(null));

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
        CombatPredictionController.Clear();
    }

    private static void Cleanup()
    {
        Clear();
        CombatPredictionProjectionController.SetEndTurnButton(null);
    }

    private static bool ShouldDeferRefresh()
    {
        var action = RunManager.Instance.ActionExecutor.CurrentlyRunningAction;
        return action is { State: GameActionState.Executing } && ActionQueueSet.IsGameActionPlayerDriven(action);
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

    private static void OnSettingsValueWritten(IModSettingsBinding binding)
    {
        if (IsHealthBarColorBinding(binding))
        {
            DamagePredictionHealthBarForecast.RefreshActiveForecasts();
        }
        else if (IsDisplayModeBinding(binding))
        {
            RunSafely(CombatPredictionProjectionController.RefreshEndTurnDisplay);
        }
        else
        {
            RefreshSafely();
        }
    }

    private static bool IsHealthBarColorBinding(IModSettingsBinding binding) =>
        ReferenceEquals(binding, SettingsUiBindings.DamagePredictionHealthBarColor) ||
        ReferenceEquals(binding, SettingsUiBindings.EnemyTurnDamageHealthBarColor);

    private static bool IsDisplayModeBinding(IModSettingsBinding binding) =>
        ReferenceEquals(binding, SettingsUiBindings.EndTurnDamageIndicatorDisplayMode) ||
        ReferenceEquals(binding, SettingsUiBindings.EndTurnHealthBarForecastDisplayMode) ||
        ReferenceEquals(binding, SettingsUiBindings.EndTurnCardHighlightDisplayMode) ||
        ReferenceEquals(binding, SettingsUiBindings.CardHighlightSourceIconsEnabled);
}
