using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.UI;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat.Controllers;

/// <summary>Describes which interaction owns a combat prediction session's presentation.</summary>
internal enum CombatInteractionMode
{
    /// <summary>Allows automatic target resolution and exposes HoverTips through the ordinary hover UI.</summary>
    Hover,

    /// <summary>Owns an initiated action; source adapters decide which action-specific HoverTip surfaces to expose.</summary>
    Use
}

/// <summary>
/// Tracks the target and computed projection for one card or potion interaction.
/// </summary>
/// <remarks>
/// Source-specific adapters remain responsible for holder identity, ordinary HoverTip integration, explicit HoverTip
/// placement, and asynchronous game lifecycle cleanup.
/// </remarks>
internal abstract class CombatInteractionSession(CombatInteractionMode mode) : IDisposable
{
    private CombatPredictionTargetObserver? _targetObserver;
    private bool _disposed;

    /// <summary>The exact original card or potion identity simulated by this session.</summary>
    public abstract AbstractModel Source { get; }

    /// <summary>The interaction that owns this session's presentation.</summary>
    public CombatInteractionMode Mode { get; } = mode;

    /// <summary>Whether the session is currently observing target changes.</summary>
    public bool IsTargeting => _targetObserver is not null;

    /// <summary>The last hovered target, retained after targeting ends for comparison with the play request.</summary>
    public Creature? Target { get; private set; }

    /// <summary>The most recently completed projection, or <see langword="null"/> when none should be presented.</summary>
    public CombatActionPredictionProjection? Projection { get; private set; }

    /// <summary>The most recently computed hover tips, or an empty list when none should be presented.</summary>
    public IReadOnlyList<IHoverTip> HoverTips { get; private set; } = [];

    /// <summary>Whether the projection has any hover tips to present.</summary>
    public bool HasHoverTips => HoverTips.Count > 0;

    /// <summary>
    /// Enters explicit targeting, clears any automatically resolved projection, and observes actual target changes.
    /// </summary>
    /// <remarks>
    /// Callers must invoke this before the target manager synchronously reports already-focused targets.
    /// A missing or unhovered target clears the projection instead of falling back to automatic target resolution.
    /// </remarks>
    public void BeginTargeting(NTargetManager targetManager)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (Mode != CombatInteractionMode.Use || IsTargeting)
        {
            throw new InvalidOperationException("Only a non-targeting action session can begin targeting.");
        }

        Target = null;

        _targetObserver = new CombatPredictionTargetObserver(targetManager);
        _targetObserver.TargetChanged += OnTargetChanged;
        _targetObserver.TargetingFinishing += OnTargetingFinishing;
        CombatPredictionController.RefreshInteraction(this);
    }

    /// <summary>Stops target observation and releases the source-specific presentation.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        EndTargeting();
    }

    /// <summary>Whether targeting completion also ends the interaction. Otherwise the source handles session cleanup.</summary>
    protected virtual bool ReleaseOnTargetingFinished => true;

    /// <summary>Runs the source-specific facade for the supplied explicit or automatically resolved target.</summary>
    protected abstract CombatActionPredictionProjection? Predict(Creature? target);

    protected abstract void ShowTargetingHoverTips();

    protected abstract void ClearTargetingHoverTips();

    protected abstract void RefreshExistingHoverTips();

    public void Refresh(bool initial = false)
    {
        var hadTips = HasHoverTips;
        RefreshProjection();
        if (IsTargeting)
        {
            RefreshTargetingHoverTips();
        }
        else if (!initial && (hadTips || HasHoverTips))
        {
            RefreshExistingHoverTips();
        }
    }

    private void OnTargetChanged(Creature? target)
    {
        Target = target;
        CombatPredictionController.RefreshInteraction(this);
    }

    private void OnTargetingFinishing()
    {
        if (ReleaseOnTargetingFinished)
        {
            CombatPredictionController.Release(this);
        }
        else
        {
            EndTargeting();
        }
    }

    private void RefreshProjection()
    {
        Projection = null;
        HoverTips = [];
        if ((IsTargeting || Target != null) &&
            (Target?.IsAlive != true || Target.CombatState?.ContainsCreature(Target) != true))
        {
            return;
        }

        try
        {
            Projection = Predict(Target);
            HoverTips = CombatPredictionDisplay.GetActionHoverTips(Projection);
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"Combat prediction failed for {Source.Id} targeting {Target?.LogName}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_prediction_session",
                "refresh_projection",
                new
                {
                    Source = TelemetryContext.ForModel(Source),
                    Target = Target is null ? null : TelemetryContext.ForCreature(Target)
                });
        }
    }

    private void RefreshTargetingHoverTips()
    {
        ClearTargetingHoverTips();
        if (HasHoverTips)
        {
            ShowTargetingHoverTips();
        }
    }

    private void EndTargeting()
    {
        if (_targetObserver is null)
        {
            return;
        }

        _targetObserver.Dispose();
        _targetObserver = null;
        ClearTargetingHoverTips();
    }
}
