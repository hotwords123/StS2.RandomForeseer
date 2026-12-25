using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    private readonly PredictionTrace _trace = new();

    public DecisionProviders<CombatDecisionProvider>? CombatProviders { get; }

    public DecisionProviders<RunDecisionProvider>? RunProviders { get; }

    public CombatPredictionState State { get; }

    public CombatPredictionRngSet Rng { get; }

    public PredictionStateStore StateStore { get; } = new();

    public CombatPredictionHistory History { get; }

    public PredictionTraceFrame? CurrentFrame => _trace.Current;

    public bool OmitChainedAutoPlay { get; set; }

    public bool OmitRandomTargetEffects { get; set; }

    public bool OmitRandomOrbChannels { get; set; }

    /// <summary>
    /// Mirrors <see cref="CombatTurnState.IsInProgress"/>.
    /// </summary>
    public bool IsInProgress { get; private set; } = true;

    /// <summary>
    /// Mirrors <see cref="CombatTurnState.PendingLoss"/>.
    /// </summary>
    public bool IsAboutToLose { get; private set; }

    /// <summary>
    /// Mirrors <see cref="CombatManager.IsEnding"/>.
    /// </summary>
    public bool IsEnding => IsCombatEnding();

    /// <summary>
    /// Mirrors <see cref="CombatManager.IsOverOrEnding"/>.
    /// </summary>
    public bool IsOverOrEnding => !IsInProgress || IsEnding;

    public CombatPredictionSimulator(CombatState combatState)
    {
        State = new CombatPredictionState(this, combatState);
        Rng = CombatPredictionRngSet.From(combatState.RunState.Rng);
        History = new CombatPredictionHistory(this);
        CombatProviders = PredictionApi.CreateCombatProviders(combatState);
        RunProviders = PredictionApi.CreateRunProviders(combatState.RunState);
    }

    /// <summary>
    /// Mirrors the prediction-relevant boundary of <see cref="CombatManager.LoseCombat"/>.
    /// </summary>
    public void LoseCombat()
    {
        IsAboutToLose = true;
    }

    /// <summary>
    /// Mirrors the prediction-relevant boundary of <see cref="CombatManager.CheckWinCondition()"/>.
    /// </summary>
    /// <remarks>
    /// At a safe point, end the simulation by clearing <see cref="IsInProgress"/>.
    /// Vanilla combat teardown and post-combat effects are outside the forecast.
    /// </remarks>
    public bool CheckWinCondition()
    {
        if (!IsAboutToLose && !IsEnding)
        {
            return false;
        }

        IsAboutToLose = false;
        IsInProgress = false;
        return true;
    }

    public IDisposable PushActionSource(AbstractModel model, PredictionActionKind action)
    {
        return _trace.Push(model, PredictionInvocation.ForAction(action));
    }

    public IDisposable PushMethodSource(AbstractModel model, MirrorMethodSpec method)
    {
        return _trace.Push(model, PredictionInvocation.ForMethod(method.BaseMethod));
    }

    private AbstractModel? GetCurrentSource()
    {
        // Card traces identify the original for history ownership. Providers need the current preview.
        var source = CurrentFrame?.Source;
        return source is CardModel card ? State.FindCard(card)?.Preview ?? card : source;
    }

    private bool IsCombatEnding()
    {
        if (!IsInProgress)
        {
            return false;
        }

        if (IsAboutToLose)
        {
            return true;
        }

        return !State.Enemies.Any(enemy => State.GetCreature(enemy).IsAlive && enemy.IsPrimaryEnemy) &&
               !HookMirrors.ShouldStopCombatFromEnding(this);
    }
}
