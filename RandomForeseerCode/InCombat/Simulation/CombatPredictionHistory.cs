using System.Runtime.InteropServices;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.ObjectGraph;

namespace RandomForeseer.InCombat.Simulation;

/// <summary>
/// Stores prediction-only combat events in simulation order without touching live combat history.
/// Deferred events use separate original and resolved entries; the resolved entry carries the final snapshot and
/// risk boundary while the original entry determines semantic order.
/// </summary>
internal sealed class CombatPredictionHistory(CombatPredictionSimulator simulator)
{
    private readonly List<CombatPredictionHistoryEntry> _entries = [];
    private readonly Dictionary<Type, int> _entryCounts = [];

    private readonly Dictionary<CombatPredictionHistoryEntry, CombatPredictionHistoryEntry> _completions =
        new(ReferenceEqualityComparer.Instance);

    public IReadOnlyList<CombatPredictionHistoryEntry> Entries => _entries;

    public IEnumerable<TEntry> OfType<TEntry>()
        where TEntry : CombatPredictionHistoryEntry
    {
        return _entries.OfType<TEntry>();
    }

    public int Count<TEntry>()
        where TEntry : CombatPredictionHistoryEntry
    {
        return _entryCounts.GetValueOrDefault(typeof(TEntry), 0);
    }

    public IEnumerable<CombatHistoryEntry> LiveEntriesThisTurn()
    {
        var state = simulator.State;
        return state.CurrentSide == state.CombatState.CurrentSide
            ? CombatManager.Instance.History.Entries
                .Where(entry => entry.HappenedThisTurn(state.CombatState))
            : [];
    }

    public IEnumerable<TEntry> LiveEntriesThisTurn<TEntry>() where TEntry : CombatHistoryEntry =>
        LiveEntriesThisTurn().OfType<TEntry>();

    public IEnumerable<CombatPredictionHistoryEntry> EntriesThisTurn()
    {
        var state = simulator.State;
        return _entries.Where(entry => entry.CurrentSide == state.CurrentSide);
    }

    public IEnumerable<TEntry> EntriesThisTurn<TEntry>() where TEntry : CombatPredictionHistoryEntry =>
        EntriesThisTurn().OfType<TEntry>();

    /// <summary>Enumerates live and simulated play starts for the current side of the current turn.</summary>
    public IEnumerable<CardPlay> CardPlaysStartedThisTurn =>
        LiveEntriesThisTurn<CardPlayStartedEntry>().Select(entry => entry.CardPlay)
            .Concat(EntriesThisTurn<CombatPredictionCardPlayStartedEntry>().Select(entry => entry.CardPlay));

    /// <summary>Enumerates live and simulated completed plays for the current side of the current turn.</summary>
    public IEnumerable<CardPlay> CardPlaysFinishedThisTurn =>
        LiveEntriesThisTurn<CardPlayFinishedEntry>().Select(entry => entry.CardPlay)
            .Concat(EntriesThisTurn<CombatPredictionCardPlayFinishedEntry>().Select(entry => entry.CardPlay));

    /// <summary>
    /// Aggregates risk through the specified boundary index.
    /// </summary>
    public IEnumerable<CombatPredictionRiskEntry> GetRiskEntriesThrough(int index) =>
        _entries.Take(index + 1).OfType<CombatPredictionRiskEntry>();

    public void RecordRisk(PredictionRiskReason reason)
    {
        Record(new CombatPredictionRiskEntry { Reason = reason });
    }

    public void ArrowShot(SimArrowSlot slot)
    {
        Record(new CombatPredictionArrowShotEntry { Slot = slot });
    }

    public void CardAfflicted(PredictedCard card, AfflictionModel affliction)
    {
        Record(new CombatPredictionCardAfflictedEntry
        {
            Card = card,
            Affliction = affliction
        });
    }

    public void CardExhausted(PredictedCard card)
    {
        Record(new CombatPredictionCardExhaustedEntry { Actor = card.Preview.Owner.Creature });
    }

    public CombatPredictionCardDrawnEntry CardDrawn(PredictedCard card, bool fromHandDraw)
    {
        return Record(new CombatPredictionCardDrawnEntry
        {
            Actor = card.Preview.Owner.Creature,
            Card = card,
            FromHandDraw = fromHandDraw
        });
    }

    public void CardDrawResolved(CombatPredictionCardDrawnEntry originalEntry, PredictedCard card)
    {
        Complete(originalEntry, new CombatPredictionCardDrawResolvedEntry
        {
            OriginalEntry = originalEntry,
            PreviewCard = ModelSnapshotCopier.Copy(card.Preview)
        });
    }

    public void CardMoved(SimCardPileAddResult result, PileType actualPileType)
    {
        Record(new CombatPredictionCardMovedEntry
        {
            PreviewCard = ModelSnapshotCopier.Copy(result.CardAdded.Preview),
            OldPileType = result.OldPileType,
            TargetPileType = result.TargetPileType,
            ActualPileType = actualPileType
        });
    }

    public void CardCostsRandomized(IReadOnlyList<PredictedCard> cards)
    {
        Record(new CombatPredictionCardCostsRandomizedEntry { PreviewCards = CreatePreviewCards(cards) });
    }

    public void CardsSelected(IReadOnlyList<PredictedCard> cards)
    {
        Record(new CombatPredictionCardsSelectedEntry
        {
            SourceCards = [.. cards.SelectOriginals()],
            PreviewCards = CreatePreviewCards(cards)
        });
    }

    public void CardPlayStarted(PredictedCard card, CardPlay cardPlay)
    {
        Record(new CombatPredictionCardPlayStartedEntry
        {
            Card = card,
            CardPlay = cardPlay
        });
    }

    public void MelodiesLost(Player player)
    {
        Record(new CombatPredictionMelodiesLostEntry { Player = player });
    }

    public void CardPlayFinished(PredictedCard card, CardPlay cardPlay, bool wasEthereal)
    {
        Record(new CombatPredictionCardPlayFinishedEntry
        {
            Card = card,
            CardPlay = cardPlay,
            WasEthereal = wasEthereal
        });
    }

    public CombatPredictionCardGeneratedEntry CardGenerated(
        PredictedCard card,
        Player? creator,
        CardGenerationResultKind resultKind)
    {
        return Record(new CombatPredictionCardGeneratedEntry
        {
            Card = card,
            Creator = creator,
            ResultKind = resultKind
        });
    }

    public void CardGenerationResolved(
        CombatPredictionCardGeneratedEntry originalEntry,
        PredictedCard? card)
    {
        Complete(originalEntry, new CombatPredictionCardGenerationResolvedEntry
        {
            OriginalEntry = originalEntry,
            PreviewCard = card is null ? null : ModelSnapshotCopier.Copy(card.Preview)
        });
    }

    public void CardGenerationOptions(IReadOnlyList<PredictedCard> cards)
    {
        Record(new CombatPredictionCardGenerationOptionsEntry { PreviewCards = CreatePreviewCards(cards) });
    }

    public void AutoPlayFromDrawPile(PredictedCard card)
    {
        Record(new CombatPredictionAutoPlayFromDrawPileEntry
        {
            PreviewCard = ModelSnapshotCopier.Copy(card.Preview)
        });
    }

    public void PotionGenerated(PotionModel potion)
    {
        Record(new CombatPredictionPotionGeneratedEntry { PreviewPotion = ModelSnapshotCopier.Copy(potion) });
    }

    public void CreatureAttacked(
        Creature attacker,
        IReadOnlyList<DamageResult> hitResults)
    {
        Record(new CombatPredictionCreatureAttackedEntry
        {
            Attacker = attacker,
            HitResults = hitResults
        });
    }

    public void EnergySpent(Player player, int amount)
    {
        Record(new CombatPredictionEnergySpentEntry
        {
            Player = player,
            Amount = amount
        });
    }

    public void StarsModified(Player player, int amount)
    {
        Record(new CombatPredictionStarsModifiedEntry
        {
            Player = player,
            Amount = amount
        });
    }

    public void DamageReceived(Creature receiver, Creature? dealer, DamageResult result, PredictedCard? cardSource)
    {
        Record(new CombatPredictionDamageReceivedEntry
        {
            Receiver = receiver,
            Result = result,
            Dealer = dealer,
            CardSource = cardSource
        });
    }

    public void AttackSkippedByStun(Creature receiver)
    {
        Record(new CombatPredictionAttackSkippedByStunEntry { Receiver = receiver });
    }

    public void HpClamped(Creature creature, int hpLost)
    {
        Record(new CombatPredictionHpClampedEntry { Receiver = creature, HpLost = hpLost });
    }

    public void CreatureKilled(Creature creature, int hpLost, bool wasDeathPrevented, bool isDeathCleanup)
    {
        Record(new CombatPredictionCreatureKilledEntry
        {
            Receiver = creature,
            HpLost = hpLost,
            WasDeathPrevented = wasDeathPrevented,
            IsDeathCleanup = isDeathCleanup
        });
    }

    public void CreatureHealed(Creature receiver, int hpHealed, bool wasRevived)
    {
        Record(new CombatPredictionCreatureHealedEntry
        {
            Receiver = receiver,
            HpHealed = hpHealed,
            WasRevived = wasRevived
        });
    }

    public void OrbChanneled(OrbModel orb)
    {
        Record(new CombatPredictionOrbChanneledEntry { Orb = orb });
    }

    public void PowerReceived(PowerModel power, decimal amount, int resultingAmount, Creature? applier)
    {
        Record(new CombatPredictionPowerReceivedEntry
        {
            Power = power,
            Amount = amount,
            ResultingAmount = resultingAmount,
            Applier = applier
        });
    }

    public void BlockGained(Creature creature, int amount, CardPlay? cardPlay, ValueProp props)
    {
        Record(new CombatPredictionBlockGainedEntry
        {
            Creature = creature,
            Amount = amount,
            CardPlay = cardPlay,
            Props = props
        });
    }

    /// <summary>
    /// Returns the resolution paired with one exact deferred started-entry instance.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the entry is unresolved, belongs to another history, or has a different resolution type.
    /// </exception>
    public TResolved GetResolvedEntry<TResolved>(CombatPredictionHistoryEntry originalEntry)
        where TResolved : CombatPredictionHistoryEntry
    {
        var resolvedEntry = _completions.GetValueOrDefault(originalEntry)
                            ?? throw new InvalidOperationException("The deferred history entry has not been resolved.");

        return resolvedEntry as TResolved
               ?? throw new InvalidOperationException("The deferred history entry has an invalid resolution type.");
    }

    private TEntry Record<TEntry>(TEntry entry)
        where TEntry : CombatPredictionHistoryEntry
    {
        entry.Index = _entries.Count;
        entry.Trace = simulator.CurrentFrame;
        entry.CurrentSide = simulator.State.CurrentSide;
        entry.CurrentPhase = simulator.State.CurrentPhase;
        _entries.Add(entry);
        CollectionsMarshal.GetValueRefOrAddDefault(_entryCounts, entry.GetType(), out _)++;
        return entry;
    }

    private static IReadOnlyList<CardModel> CreatePreviewCards(IEnumerable<PredictedCard> cards)
    {
        return [.. cards.Select(static card => ModelSnapshotCopier.Copy(card.Preview))];
    }

    private void Complete(CombatPredictionHistoryEntry originalEntry, CombatPredictionHistoryEntry resolvedEntry)
    {
        ValidateOwnership(originalEntry);
        if (_completions.ContainsKey(originalEntry))
        {
            throw new InvalidOperationException("The deferred history entry has already been resolved.");
        }

        Record(resolvedEntry);
        _completions.Add(originalEntry, resolvedEntry);
    }

    private void ValidateOwnership(CombatPredictionHistoryEntry entry)
    {
        var index = entry.Index;
        if (index < 0 || index >= _entries.Count || !ReferenceEquals(_entries[index], entry))
        {
            throw new InvalidOperationException("The history entry does not belong to this history.");
        }
    }
}
