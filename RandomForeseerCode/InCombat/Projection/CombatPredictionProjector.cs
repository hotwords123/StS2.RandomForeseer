using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Projection;

/// <summary>
/// Streams completed combat prediction history into hover tips, damage, and card highlights.
/// </summary>
/// <remarks>
/// Card and potion projections use the root action to scope effects.
/// End-turn projections read the full timeline and can scope non-damage effects to one player.
/// </remarks>
internal sealed class CombatPredictionProjector
{
    private const int MaxHoverTips = 10;

    private readonly CombatPredictionHistory _history;
    private readonly PredictionTraceFrame? _rootFrame;
    private readonly Player? _playerFilter;

    private readonly Dictionary<Type, EntryProjectionRule> _rules = [];

    private readonly List<IHoverTip> _hoverTips = [];
    private readonly Dictionary<CardModel, List<AbstractModel>> _cardHighlightSources = [];
    private readonly Dictionary<Creature, List<DamagePredictionEntry>> _damageEntries = [];
    private readonly Dictionary<Creature, int> _doomAmounts = [];
    private readonly HashSet<Creature> _killedCreatures = [];
    private int _maxRelevantIndex;

    private readonly CombatPredictionCausalTipBuilder _causalTips;

    /// <summary>
    /// Projects a card or potion action, or the full end-turn history.
    /// </summary>
    /// <param name="history">The completed history of the action or end-turn simulation.</param>
    /// <param name="rootFrame">
    /// The root <see cref="PredictionActionKind.CardPlay"/> or <see cref="PredictionActionKind.PotionUse"/> frame,
    /// or <see langword="null"/> for a complete end-turn simulation.
    /// </param>
    /// <param name="playerFilter">The owner of projected non-damage effects, or <see langword="null"/> for all players.</param>
    /// <returns>A presentation projection containing only results accepted by enabled feature policies.</returns>
    /// <remarks>
    /// An action frame must come from the same simulation as the history. Entries are dispatched in timeline order.
    /// Deferred entries use their resolved snapshot and completion boundary.
    /// </remarks>
    public static CombatPredictionProjection Project(
        CombatPredictionHistory history,
        PredictionTraceFrame? rootFrame,
        Player? playerFilter = null)
    {
        var projector = new CombatPredictionProjector(history, rootFrame, playerFilter);
        projector.RegisterRules(ModData.Settings);
        projector.DispatchEntries(history.Entries);
        return projector.FinalizeProjection();
    }

    /// <summary>
    /// Projects damage from the first end-turn history entry while accounting for risk from preceding actions.
    /// </summary>
    public static DamageProjection ProjectTurnEndDamage(CombatPredictionHistory history, int startIndex)
    {
        var projector = new CombatPredictionProjector(history, startIndex: startIndex);
        projector.RegisterDamageRules(ModData.Settings);
        projector.DispatchEntries(history.Entries.Skip(startIndex));

        return new DamageProjection(projector.BuildDamagePrediction(), projector.GetRisk());
    }

    private CombatPredictionProjector(
        CombatPredictionHistory history,
        PredictionTraceFrame? rootFrame = null,
        Player? playerFilter = null,
        int startIndex = 0)
    {
        if (rootFrame is not null &&
            rootFrame.Invocation.Action is not (PredictionActionKind.CardPlay or PredictionActionKind.PotionUse))
        {
            throw new ArgumentException(
                $"Root frame must be a card-play or potion-use action, but was {rootFrame.Invocation.Action}.",
                nameof(rootFrame));
        }

        _history = history;
        _rootFrame = rootFrame;
        _playerFilter = playerFilter;
        _maxRelevantIndex = startIndex - 1;

        _causalTips = new(rootFrame);
    }

    /// <summary>
    /// Declares the single projection rule for each supported semantic history entry type.
    /// </summary>
    /// <remarks>
    /// Card- and potion-specific settings are selected once from the root action kind, so nested actions inherit the
    /// projection policy of the card or potion whose prediction the player requested.
    /// </remarks>
    private void RegisterRules(ModSettings settings)
    {
        var isPotion = _rootFrame?.Invocation.Action is PredictionActionKind.PotionUse;
        var generationMode = isPotion
            ? settings.PotionCardGenerationPredictionEnabled
                ? CardGenerationPredictionMode.All
                : CardGenerationPredictionMode.Off
            : settings.CombatCardGenerationPredictionMode;

        Register<CombatPredictionCardGeneratedEntry>(
            entry => HandleCardGenerated(entry, generationMode),
            generationMode != CardGenerationPredictionMode.Off);

        Register<CombatPredictionCardGenerationOptionsEntry>(
            HandleCardGenerationOptions,
            ShouldShowGeneratedCard(generationMode, CardGenerationResultKind.Random));

        Register<CombatPredictionPotionGeneratedEntry>(
            HandlePotionGenerated,
            settings.PotionGenerationPredictionEnabled);

        Register<CombatPredictionCardsSelectedEntry>(
            HandleCardsSelected,
            settings.CombatCardSelectionPredictionEnabled);

        Register<CombatPredictionAutoPlayFromDrawPileEntry>(
            HandleDrawPileAutoPlay,
            settings.AutoPlayFromDrawPilePredictionEnabled);

        Register<CombatPredictionCardMovedEntry>(
            HandleCardMoved,
            settings.AutoHandEntryPredictionEnabled);

        Register<CombatPredictionCardDrawnEntry>(
            HandleCardDrawn,
            isPotion ? settings.PotionDrawPredictionEnabled : settings.CardDrawPredictionEnabled);

        Register<CombatPredictionCardCostsRandomizedEntry>(
            HandleCardCostsRandomized,
            isPotion ? settings.PotionDrawPredictionEnabled : settings.CardDrawPredictionEnabled);

        Register<CombatPredictionOrbChanneledEntry>(
            HandleOrbChanneled,
            settings.CombatOrbGenerationPredictionEnabled);

        RegisterDamageRules(settings);
    }

    private void RegisterDamageRules(ModSettings settings)
    {
        Register<CombatPredictionPowerReceivedEntry>(
            HandlePowerReceived,
            settings.CombatDamagePredictionEnabled);

        Register<CombatPredictionDamageReceivedEntry>(
            HandleDamageReceived,
            settings.CombatDamagePredictionEnabled);

        Register<CombatPredictionAttackSkippedByStunEntry>(
            HandleAttackSkippedByStun,
            settings.CombatDamagePredictionEnabled && settings.EnemyAttackPredictionEnabled);

        Register<CombatPredictionHpClampedEntry>(
            HandleHpClamped,
            settings.CombatDamagePredictionEnabled);

        Register<CombatPredictionCreatureKilledEntry>(
            HandleCreatureKilled,
            settings.CombatDamagePredictionEnabled);

        Register<CombatPredictionCreatureHealedEntry>(
            HandleCreatureHealed,
            settings.CombatDamagePredictionEnabled);
    }

    private void Register<TEntry>(Func<TEntry, CombatPredictionHistoryEntry?> handler, bool enabled)
        where TEntry : CombatPredictionHistoryEntry
    {
        _rules.Add(typeof(TEntry), new EntryProjectionRule(entry => handler((TEntry)entry), enabled));
    }

    private void DispatchEntries(IEnumerable<CombatPredictionHistoryEntry> entries)
    {
        foreach (var entry in entries)
        {
            var action = entry.Trace?.FindOriginatingAction();
            if (_rootFrame != null && action?.Ancestors().Contains(_rootFrame) != true)
            {
                continue;
            }

            Dispatch(entry);
        }
    }

    private void Dispatch(CombatPredictionHistoryEntry entry)
    {
        if (!_rules.TryGetValue(entry.GetType(), out var rule))
        {
            return;
        }

        if (!rule.Enabled)
        {
            return;
        }

        if (rule.Handler(entry) is { } relevantEntry)
        {
            _maxRelevantIndex = Math.Max(_maxRelevantIndex, relevantEntry.Index);
        }
    }

    private bool MatchesPlayer(Player? owner) => _playerFilter is null || _playerFilter == owner;

    private static bool ShouldShowGeneratedCard(CardGenerationPredictionMode mode, CardGenerationResultKind kind)
    {
        return kind switch
        {
            CardGenerationResultKind.Random =>
                mode is CardGenerationPredictionMode.RandomOnly or CardGenerationPredictionMode.All,
            CardGenerationResultKind.Contextual =>
                mode is CardGenerationPredictionMode.NonRandomOnly or CardGenerationPredictionMode.All,
            _ => false
        };
    }

    private CombatPredictionHistoryEntry? HandleCardGenerated(
        CombatPredictionCardGeneratedEntry entry,
        CardGenerationPredictionMode generationMode)
    {
        if (!ShouldShowGeneratedCard(generationMode, entry.ResultKind) || !MatchesPlayer(entry.Card.Preview.Owner))
        {
            return null;
        }

        var resolved = _history.GetResolvedEntry<CombatPredictionCardGenerationResolvedEntry>(entry);
        if (resolved.PreviewCard is null)
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.Card(resolved.PreviewCard, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.GenerateCards, [resolved.PreviewCard]);
        return resolved;
    }

    private CombatPredictionHistoryEntry? HandleCardGenerationOptions(CombatPredictionCardGenerationOptionsEntry entry)
    {
        if (entry.PreviewCards is not [var card, ..] || !MatchesPlayer(card.Owner))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.CardBundle(entry.PreviewCards, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.GenerateCards, entry.PreviewCards);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandlePotionGenerated(CombatPredictionPotionGeneratedEntry entry)
    {
        if (!MatchesPlayer(entry.PreviewPotion.Owner))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.Potion(entry.PreviewPotion));
        AddCausalEffect(entry, CausalEffectKind.GeneratePotion, [entry.PreviewPotion]);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandleCardsSelected(CombatPredictionCardsSelectedEntry entry)
    {
        if (entry.PreviewCards is not [var card, ..] || !MatchesPlayer(card.Owner))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.CardBundle(entry.PreviewCards, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.SelectCards, entry.PreviewCards);

        var source = entry.Trace?.Source;
        foreach (var selected in entry.SourceCards)
        {
            if (!_cardHighlightSources.TryGetValue(selected, out var sources))
            {
                sources = [];
                _cardHighlightSources[selected] = sources;
            }

            if (source is not null && sources.All(existing => existing.Id != source.Id))
            {
                sources.Add(source);
            }
        }

        return entry;
    }

    private CombatPredictionHistoryEntry? HandleDrawPileAutoPlay(CombatPredictionAutoPlayFromDrawPileEntry entry)
    {
        if (!MatchesPlayer(entry.PreviewCard.Owner))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.Card(entry.PreviewCard, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.PlayCard, [entry.PreviewCard]);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandleCardMoved(CombatPredictionCardMovedEntry entry)
    {
        if (entry.TargetPileType != PileType.Hand || !MatchesPlayer(entry.PreviewCard.Owner))
        {
            return null;
        }

        var effect = entry.ActualPileType == PileType.Discard
            ? CausalEffectKind.HandFull
            : CausalEffectKind.PutIntoHand;

        // The listener is the moved card itself. Show the effect that triggered it as the source.
        var source = entry.Trace?.FindOriginatingEffect()?.Source;
        AddHoverTip(PredictionHoverTipFactory.Card(entry.PreviewCard, source: source));
        AddCausalEffect(entry, effect, [entry.PreviewCard]);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandleCardDrawn(CombatPredictionCardDrawnEntry entry)
    {
        if (!MatchesPlayer(entry.Card.Preview.Owner))
        {
            return null;
        }

        var resolved = _history.GetResolvedEntry<CombatPredictionCardDrawResolvedEntry>(entry);
        AddHoverTip(PredictionHoverTipFactory.Card(resolved.PreviewCard, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.DrawCards, [resolved.PreviewCard]);
        return resolved;
    }

    private CombatPredictionHistoryEntry? HandleCardCostsRandomized(CombatPredictionCardCostsRandomizedEntry entry)
    {
        if (entry.PreviewCards is not [var card, ..] || !MatchesPlayer(card.Owner))
        {
            return null;
        }

        // Snecko Oil's final full-hand snapshot supersedes the draw tips recorded before cost randomization.
        _hoverTips.Clear();
        _hoverTips.AddRange(entry.PreviewCards.Select(preview =>
            PredictionHoverTipFactory.Card(preview, source: entry.Trace?.Source)));
        return entry;
    }

    private CombatPredictionHistoryEntry? HandleOrbChanneled(CombatPredictionOrbChanneledEntry entry)
    {
        // Deterministic channels are already described by their source; only random orb identities need a tip.
        if (!MatchesPlayer(entry.Orb.Owner) ||
            entry.Trace!.Source is not (Chaos or TrashToTreasurePower or TheMagician))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.Orb(entry.Orb));
        AddCausalEffect(entry, CausalEffectKind.ChannelOrbs, [entry.Orb]);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandlePowerReceived(CombatPredictionPowerReceivedEntry entry)
    {
        if (entry.Power is not DoomPower doom || (int)entry.Amount == 0)
        {
            return null;
        }

        // A turn-end continuation starts after the action's Doom changes.
        _doomAmounts[doom.Owner] = entry.ResultingAmount;
        return entry;
    }

    private CombatPredictionHistoryEntry HandleDamageReceived(CombatPredictionDamageReceivedEntry entry)
    {
        AddDamageEntry(
            entry,
            DamagePredictionEntryType.Damage,
            entry.Receiver,
            entry.Result.TotalDamage,
            entry.Result.UnblockedDamage);
        return entry;
    }

    private CombatPredictionHistoryEntry HandleHpClamped(CombatPredictionHpClampedEntry entry)
    {
        AddDamageEntry(entry, DamagePredictionEntryType.HpClamp, entry.Receiver, entry.HpLost, entry.HpLost);
        return entry;
    }

    private CombatPredictionHistoryEntry HandleAttackSkippedByStun(CombatPredictionAttackSkippedByStunEntry entry)
    {
        AddDamageEntry(entry, DamagePredictionEntryType.AttackSkippedByStun, entry.Receiver, 0, 0);
        return entry;
    }

    private CombatPredictionHistoryEntry? HandleCreatureKilled(CombatPredictionCreatureKilledEntry entry)
    {
        if (entry.IsDeathCleanup)
        {
            return null;
        }

        if (!entry.WasDeathPrevented)
        {
            _killedCreatures.Add(entry.Receiver);
        }

        if (entry.HpLost > 0)
        {
            AddDamageEntry(entry, DamagePredictionEntryType.Kill, entry.Receiver, entry.HpLost, entry.HpLost);
        }

        return entry;
    }

    private CombatPredictionHistoryEntry? HandleCreatureHealed(CombatPredictionCreatureHealedEntry entry)
    {
        return entry.WasRevived && _killedCreatures.Remove(entry.Receiver) ? entry : null;
    }

    private DamagePrediction BuildDamagePrediction()
    {
        return new DamagePrediction(_damageEntries.Keys.Concat(_doomAmounts.Keys).Distinct()
            .ToDictionary(creature => creature, creature => new TargetDamagePrediction(
                _damageEntries.TryGetValue(creature, out var entries) ? entries : [],
                _killedCreatures.Contains(creature),
                _doomAmounts.TryGetValue(creature, out var doomAmount) ? doomAmount : null
            )));
    }

    private Dictionary<CardModel, CardHighlight> BuildCardHighlights()
    {
        return _cardHighlightSources.ToDictionary(pair => pair.Key, pair => new CardHighlight(pair.Value));
    }

    private CombatPredictionRisk GetRisk()
    {
        return new CombatPredictionRisk([.. _history.GetRiskEntriesThrough(_maxRelevantIndex)]);
    }

    private CombatPredictionProjection FinalizeProjection()
    {
        return new CombatPredictionProjection
        {
            CausalTip = _causalTips.Build(),
            EffectTips = _hoverTips,
            DamagePrediction = BuildDamagePrediction(),
            CardHighlights = BuildCardHighlights(),
            Risk = GetRisk()
        };
    }

    private void AddDamageEntry(
        CombatPredictionHistoryEntry entry,
        DamagePredictionEntryType type,
        Creature receiver,
        int totalDamage,
        int unblockedDamage)
    {
        var trace = entry.Trace ?? throw new InvalidOperationException("Damage preview has no source trace.");
        if (!_damageEntries.TryGetValue(receiver, out var entries))
        {
            entries = [];
            _damageEntries.Add(receiver, entries);
        }

        entries.Add(new DamagePredictionEntry
        {
            Type = type,
            Damage = totalDamage,
            UnblockedDamage = unblockedDamage,
            TurnSide = entry.CurrentSide,
            TurnPhase = entry.CurrentPhase,
            Source = trace.Source
        });
    }

    private void AddHoverTip(IHoverTip hoverTip)
    {
        if (_rootFrame is null && hoverTip.IsPredictionCardHoverTip())
        {
            return;
        }

        if (_hoverTips.Count < MaxHoverTips)
        {
            _hoverTips.Add(hoverTip);
        }
    }

    private void AddCausalEffect(
        CombatPredictionHistoryEntry entry,
        CausalEffectKind effect,
        IEnumerable<AbstractModel> results)
    {
        _causalTips.AddEffect(entry, effect, results);
    }

    private delegate CombatPredictionHistoryEntry? EntryHandler(CombatPredictionHistoryEntry entry);

    /// <summary>
    /// Describes the projection rule for a single semantic history entry type.
    /// </summary>
    /// <param name="Handler">Projects an enabled entry and returns the history boundary consumed for shared risk.</param>
    /// <param name="Enabled">Whether the entry type is enabled by the current settings.</param>
    private readonly record struct EntryProjectionRule(EntryHandler Handler, bool Enabled);
}
