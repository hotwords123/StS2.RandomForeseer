using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Api;
using RandomForeseer.Common;

namespace RandomForeseer.Runtime.Run;

/// <summary>Owns the run graph for one out-of-combat prediction.</summary>
/// <remarks>
/// All players in the run share this context. Resolve each source player with
/// <see cref="RuntimeContext.GetClone{T}"/> to use that player's current prediction state.
/// Only the current combat room retains its combat state and attached players' combat states.
/// Its combat card registry starts empty. Use the run for deck card operations.
/// </remarks>
internal sealed class RunContext : RuntimeContext
{
    private readonly List<RunPredictionHistoryEntry> _runHistory = [];

    public override IRunState RunState { get; }

    /// <summary>Deck choices still open in this prediction, including those from nested effects.</summary>
    /// <remarks>Current sequences simulate choices for one player and leave them unresolved.</remarks>
    public PendingDeckChoice? PendingDeckChoice => PendingDeckChoice.FromHistory(RunHistory);

    public DecisionProviders<RunDecisionProvider>? RunDecisionProviders { get; }

    /// <summary>Events in simulation order for this prediction only.</summary>
    public IReadOnlyList<RunPredictionHistoryEntry> RunHistory => _runHistory;

    /// <summary>The first known limitation of this prediction, retained even when execution succeeds.</summary>
    public RunPredictionRisk? FirstRisk { get; private set; }

    public RunContext(IRunState source)
        : base(new RuntimeGraphContext(source ?? throw new ArgumentNullException(nameof(source))))
    {
        RunState = Copy(source, "$run");
        RunDecisionProviders = PredictionApi.CreateRunProviders(source);
    }

    private RunContext(RunContext parent)
        : base(new RuntimeGraphContext(parent.RunState) { ShareMap = true })
    {
        RunState = Copy(parent.RunState, "$run");
        RunDecisionProviders = parent.RunDecisionProviders?.Fork();
        FirstRisk = parent.FirstRisk;
    }

    /// <summary>Continues from the current run and provider state on a separate prediction path.</summary>
    /// <remarks>
    /// Resolve clones from parent objects. Copy any extra roots from the parent before advancing it.
    /// Both paths must treat the captured map as read-only. Map quests can still refer to parent models.
    /// The branch inherits the first risk but starts a new trace and history. Fork only where subsequent
    /// operations do not depend on earlier history, including pending deck choices.
    /// </remarks>
    public RunContext Fork() => new(this);

    /// <summary>Rejects players from the live run or another prediction.</summary>
    public void RequirePredictionPlayer(Player player)
    {
        if (player.RunState != RunState)
        {
            throw Unsupported("Player does not belong to this prediction's run.");
        }
    }

    /// <summary>Rejects cards without an owner in this prediction's run.</summary>
    public void RequirePredictionCard(CardModel card)
    {
        if (card.RunState != RunState)
        {
            throw Unsupported("Card does not belong to this prediction's run.");
        }
    }

    /// <summary>Capture any data needed for display before subsequent operations change it.</summary>
    public void Record(RunPredictionEvent predictionEvent) =>
        _runHistory.Add(new RunPredictionHistoryEntry(predictionEvent, CurrentFrame));

    /// <summary>See <see cref="IRunState.IterateHookListeners"/> outside combat.</summary>
    public IEnumerable<AbstractModel> IterateHookListeners() =>
        CompatibilityUtils.FilterHookListeners(RunState.IterateHookListeners(null));

    /// <summary>Copies the original merchant inventory into the same graph as its player.</summary>
    /// <remarks>
    /// The merchant synchronizer owns the inventory outside the run graph. Supply it before the first
    /// inventory operation, then resolve individual source entries with <see cref="RuntimeContext.GetClone{T}"/>.
    /// </remarks>
    public MerchantInventory CopyMerchantInventory(MerchantInventory source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Require an existing player mapping before a new root can pull in an unrelated run.
        _ = GetClone(source.Player);
        return Copy(source, "$merchantInventory");
    }

    /// <summary>Copies an active event with its options, owner and current RNG progress.</summary>
    /// <remarks>The event synchronizer holds the mutable event outside the run graph.</remarks>
    public TEvent CopyEvent<TEvent>(TEvent source) where TEvent : EventModel
    {
        ArgumentNullException.ThrowIfNull(source);

        _ = GetClone(source.Owner ?? throw Unsupported("Event has no owner."));
        return Copy(source, "$event");
    }

    /// <summary>Resolves a current option or copies a separate option supplied by the button.</summary>
    /// <remarks>
    /// Read captured choice data without invoking the callbacks, which can still access global services.
    /// Event subscriptions and hover tips are omitted.
    /// </remarks>
    public EventOption CopyEventOption(EventOption source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Copy(source, "$eventOption");
    }

    /// <summary>Copies an offered relic with its rolled state. Each canonical offer starts a new mutable instance.</summary>
    public RelicModel CopyRelicForPickup(RelicModel source)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (!source.IsMutable)
        {
            return source.ToMutable();
        }

        if (source.Owner is { } owner)
        {
            _ = GetClone(owner);
        }

        return Copy(source, "$relic");
    }

    /// <summary>Resolves a source stream, including event RNGs held outside the run.</summary>
    public Rng CopyRng(Rng source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Copy(source, "$rng");
    }

    /// <summary>Preserves shared RNG overrides and filter targets. Review filters for global access before use.</summary>
    public CardCreationOptions CopyCardCreationOptions(CardCreationOptions source)
    {
        ArgumentNullException.ThrowIfNull(source);

        return Copy(source, "$cardCreationOptions");
    }

    /// <summary>Copies a reward page for cross-reward effects. Resolve its individual offers with <see cref="RuntimeContext.GetClone{T}"/>.</summary>
    public RewardsSet CopyRewardsSet(RewardsSet source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _ = GetClone(source.Player);
        return Copy(source, "$rewardsSet");
    }

    /// <summary>Captures the offered cards and generation options for synchronous mirrors.</summary>
    /// <remarks>
    /// Selection services, UI and event subscriptions are omitted. Identify supported AfterGenerated
    /// handlers on the original reward and mirror their effects separately.
    /// </remarks>
    public CardReward CopyCardReward(CardReward source)
    {
        ArgumentNullException.ThrowIfNull(source);

        _ = GetClone(source.Player);
        return Copy(source, "$cardReward");
    }

    protected override void RecordRiskCore(
        PredictionRiskReason reason,
        PredictionTraceFrame? trace,
        MethodInfo? method,
        string? detail)
    {
        FirstRisk ??= new RunPredictionRisk(reason, trace, method, detail);
    }
}

/// <summary>An unresolved deck change. Possible additions need not be obtainable together.</summary>
internal sealed record PendingDeckChoice(IReadOnlyList<CardModel> PossibleAdditions)
{
    public static PendingDeckChoice? FromHistory(IReadOnlyList<RunPredictionHistoryEntry> history)
    {
        var hasPendingChange = false;
        List<CardModel> additions = [];
        foreach (var entry in history)
        {
            switch (entry.Event)
            {
                case DeckRemovalPending or DeckUpgradePending or DeckTransformChoicesGenerated:
                    hasPendingChange = true;
                    break;

                case DeckCardChoicesGenerated choices:
                    additions.AddRange(choices.Cards);
                    break;

                case CardRewardOffered reward:
                    additions.AddRange(reward.Cards);
                    break;
            }
        }

        return hasPendingChange || additions.Count > 0 ? new PendingDeckChoice(additions) : null;
    }
}

internal sealed record RunPredictionRisk(
    PredictionRiskReason Reason,
    PredictionTraceFrame? Trace,
    MethodInfo? Method,
    string? Detail);
