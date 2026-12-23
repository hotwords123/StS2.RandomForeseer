using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Api;
using RandomForeseer.Common;

namespace RandomForeseer.Runtime.Run;

/// <summary>Owns the run graph for one out-of-combat prediction.</summary>
/// <remarks>
/// All players in the run share this context. Resolve each original player with
/// <see cref="RuntimeContext.GetClone{T}"/> to use that player's current prediction state.
/// </remarks>
internal sealed class RunContext : RuntimeContext
{
    private readonly List<RunPredictionHistoryEntry> _history = [];

    public override IRunState RunState { get; }

    public NetGameType NetGameType { get; init; } = NetGameType.Singleplayer;

    public bool FairModeEnabled { get; set; }

    /// <summary>The copied relic whose reward page still offers another unclaimed reward.</summary>
    public RelicModel? RelicWithOtherPendingReward { get; set; }

    /// <summary>Deck choices still open in this prediction, including those from nested effects.</summary>
    /// <remarks>Current sequences simulate choices for one player and leave them unresolved.</remarks>
    public PendingDeckChoice? PendingDeckChoice => PendingDeckChoice.FromHistory(History);

    public DecisionProviders<RunDecisionProvider>? DecisionProviders { get; }

    /// <summary>Events in simulation order for this prediction only.</summary>
    public IReadOnlyList<RunPredictionHistoryEntry> History => _history;

    /// <summary>The first known limitation of this prediction, retained even when execution succeeds.</summary>
    public RunPredictionRisk? FirstRisk { get; private set; }

    public RunContext(IRunState source)
    {
        ArgumentNullException.ThrowIfNull(source);

        RunState = Copy(source, "$run");
        DecisionProviders = PredictionApi.CreateRunProviders(source);
    }

    public bool Allows(PredictionFairness fairness) => !FairModeEnabled || fairness.IsFair(NetGameType);

    /// <summary>Records a fair-mode skip when the caller must omit the current effect.</summary>
    public bool AllowOrRecordRisk(PredictionFairness fairness)
    {
        if (Allows(fairness))
        {
            return true;
        }

        RecordRisk(PredictionRiskReason.SkippedByFairMode, null);
        return false;
    }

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
        _history.Add(new RunPredictionHistoryEntry(predictionEvent, CurrentFrame));

    /// <summary>See <see cref="IRunState.IterateHookListeners"/> outside combat.</summary>
    public IEnumerable<AbstractModel> IterateHookListeners() =>
        CompatibilityUtils.FilterHookListeners(RunState.IterateHookListeners(null));

    /// <summary>Mirrors <see cref="ICardScope.CreateCard{T}(Player)"/>.</summary>
    public T CreateCard<T>(Player owner) where T : CardModel =>
        (T)CreateCard(ModelDb.Card<T>(), owner);

    /// <summary>Mirrors <see cref="ICardScope.CreateCard(CardModel, Player)"/>.</summary>
    public CardModel CreateCard(CardModel canonicalCard, Player owner)
    {
        RequirePredictionPlayer(owner);

        var card = canonicalCard.ToMutable();
        RunState.AddCard(card, owner);
        // CardModel.AfterCreated is not mirrored. Current predictions do not depend on it.
        return card;
    }

    /// <summary>Mirrors <see cref="ICardScope.CloneCard"/>.</summary>
    public CardModel CloneCard(CardModel mutableCard)
    {
        RequirePredictionCard(mutableCard);
        return RunState.CloneCard(mutableCard);
    }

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
    /// <remarks>Use the copied choice data only. Live callbacks and hover tips are omitted.</remarks>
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
