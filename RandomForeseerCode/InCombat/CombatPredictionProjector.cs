using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.Common.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat;

/// <summary>
/// Contains the presentation payload produced from one unified combat-action simulation.
/// </summary>
internal class CombatPredictionProjection(
    IReadOnlyList<IHoverTip> hoverTips,
    DamagePrediction damagePrediction,
    IReadOnlyDictionary<CardModel, CardHighlight> cardHighlights,
    IPredictionRisk risk,
    bool isTruncated)
{
    /// <summary>Ordered prediction tips before the game separates text and card containers.</summary>
    public IReadOnlyList<IHoverTip> HoverTips { get; } = hoverTips;

    public DamagePrediction DamagePrediction { get; } = damagePrediction;

    /// <summary>Selected original cards mapped to their direct effect sources, deduplicated by model ID.</summary>
    public IReadOnlyDictionary<CardModel, CardHighlight> CardHighlights { get; } = cardHighlights;

    /// <summary>Shared risk accumulated through the completion boundaries of accepted results.</summary>
    public IPredictionRisk Risk { get; } = risk;

    public bool IsTruncated { get; } = isTruncated;

    protected CombatPredictionProjection(CombatPredictionProjection projection)
        : this(
            projection.HoverTips,
            projection.DamagePrediction,
            projection.CardHighlights,
            projection.Risk,
            projection.IsTruncated)
    {
    }
}

internal sealed class CombatPredictionProjectionWithTurnEnd(
    CombatPredictionProjection projection,
    DamageProjection turnEndDamage) : CombatPredictionProjection(projection)
{
    public DamageProjection TurnEndDamage { get; } = turnEndDamage;
}

internal sealed record DamageProjection(DamagePrediction DamagePrediction, IPredictionRisk Risk);

/// <summary>
/// Streams completed combat prediction history into hover tips, damage, and card highlights.
/// </summary>
/// <remarks>
/// Card and potion projections use the root action to scope effects and apply the chained prediction setting.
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
    private readonly Dictionary<Creature, List<DamagePredictionLine>> _damageLines = [];
    private readonly List<CombatPredictionHistoryEntry> _relevantEntries = [];

    // Once an entry owned by a nested action triggers the chained-prediction gate, no later entry may contribute.
    private bool _projectionTruncated;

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
        var projector = new CombatPredictionProjector(history, rootFrame: null, playerFilter: null);
        projector.RegisterDamageRules(ModData.Settings);
        projector.DispatchEntries(history.Entries.Skip(startIndex));

        // An empty forecast is still a prediction about the whole continuation.
        var risk = projector._relevantEntries.Count == 0
            ? history.GetCurrentRisk()
            : history.GetRisk(projector._relevantEntries);
        return new DamageProjection(projector.BuildDamagePrediction(), risk);
    }

    private CombatPredictionProjector(
        CombatPredictionHistory history,
        PredictionTraceFrame? rootFrame,
        Player? playerFilter)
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
        var rootAction = _rootFrame?.Invocation.Action;

        Register<CombatPredictionCardGeneratedEntry>(
            HandleCardGenerated,
            rootAction is PredictionActionKind.PotionUse
                ? settings.PotionCardGenerationPredictionEnabled
                : settings.CombatCardGenerationPredictionEnabled);

        Register<CombatPredictionCardGenerationOptionsEntry>(
            HandleCardGenerationOptions,
            rootAction is PredictionActionKind.PotionUse
                ? settings.PotionCardGenerationPredictionEnabled
                : settings.CombatCardGenerationPredictionEnabled);

        Register<CombatPredictionPotionGeneratedEntry>(
            HandlePotionGenerated,
            settings.PotionGenerationPredictionEnabled);

        Register<CombatPredictionCardsSelectedEntry>(
            HandleCardsSelected,
            settings.CombatCardSelectionPredictionEnabled);

        Register<CombatPredictionAutoPlayFromDrawPileEntry>(
            HandleDrawPileAutoPlay,
            settings.AutoPlayFromDrawPilePredictionEnabled);

        Register<CombatPredictionCardDrawnEntry>(
            HandleCardDrawn,
            rootAction is PredictionActionKind.PotionUse
                ? settings.PotionDrawPredictionEnabled
                : settings.CardDrawPredictionEnabled);

        Register<CombatPredictionCardCostsRandomizedEntry>(
            HandleCardCostsRandomized,
            rootAction is PredictionActionKind.PotionUse
                ? settings.PotionDrawPredictionEnabled
                : settings.CardDrawPredictionEnabled);

        Register<CombatPredictionOrbChanneledEntry>(
            HandleOrbChanneled,
            settings.CombatOrbGenerationPredictionEnabled);

        RegisterDamageRules(settings);
    }

    private void RegisterDamageRules(ModSettings settings)
    {
        Register<CombatPredictionDamageReceivedEntry>(
            HandleDamage,
            settings.CombatDamagePredictionEnabled);

        Register<CombatPredictionHpClampedEntry>(
            HandleHpClamped,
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
            if (_projectionTruncated)
            {
                break;
            }

            Dispatch(entry);
        }
    }

    /// <summary>
    /// Applies the root-action projection rule for the entry's exact semantic type.
    /// </summary>
    /// <remarks>
    /// With a root frame, only entries in its trace are eligible. When chained prediction is disabled, the first
    /// entry owned by a nested action truncates the remaining timeline even if that entry type has no projection rule.
    /// </remarks>
    private void Dispatch(CombatPredictionHistoryEntry entry)
    {
        if (_rootFrame != null)
        {
            if (entry.Trace?.FindOriginatingAction() is not { } actionFrame ||
                !actionFrame.Ancestors().Contains(_rootFrame))
            {
                return;
            }

            if (!ModData.Settings.ChainedCardEffectPredictionEnabled && actionFrame != _rootFrame)
            {
                _projectionTruncated = true;
                return;
            }
        }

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
            _relevantEntries.Add(relevantEntry);
        }
    }

    private bool MatchesPlayer(Player? owner) => _playerFilter is null || _playerFilter == owner;

    private CombatPredictionHistoryEntry? HandleCardGenerated(CombatPredictionCardGeneratedEntry entry)
    {
        if (entry.ResultKind is CardGenerationResultKind.Fixed || !MatchesPlayer(entry.Card.Preview.Owner))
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
        if (!MatchesPlayer(entry.Card.Preview.Owner))
        {
            return null;
        }

        AddHoverTip(PredictionHoverTipFactory.Card(entry.Card.Preview, source: entry.Trace?.Source));
        AddCausalEffect(entry, CausalEffectKind.PlayCard, [entry.Card.Preview]);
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

    private CombatPredictionHistoryEntry? HandleDamage(CombatPredictionDamageReceivedEntry entry)
    {
        return AddDamageLine(
            entry,
            entry.Receiver,
            entry.Result.TotalDamage,
            entry.Result.UnblockedDamage,
            entry.Result.WasTargetKilled);
    }

    private CombatPredictionHistoryEntry? HandleHpClamped(CombatPredictionHpClampedEntry entry)
    {
        return AddDamageLine(entry, entry.Receiver, entry.HpLost, entry.HpLost, wasTargetKilled: false);
    }

    private DamagePrediction BuildDamagePrediction()
    {
        return _damageLines.Count == 0
            ? DamagePrediction.Empty
            : new DamagePrediction([
                .. _damageLines.Select(pair => new DamagePredictionTarget(pair.Key, pair.Value))
            ]);
    }

    private CombatPredictionHistoryEntry? AddDamageLine(
        CombatPredictionHistoryEntry entry,
        Creature receiver,
        int totalDamage,
        int unblockedDamage,
        bool wasTargetKilled)
    {
        var trace = entry.Trace ?? throw new InvalidOperationException("Damage preview has no source trace.");
        var settings = ModData.Settings;
        if (!settings.OrbDamagePredictionEnabled &&
            trace.Ancestors().Any(static frame => frame.Source is OrbModel))
        {
            return null;
        }

        if (!settings.RandomTargetAttackPredictionEnabled &&
            trace.Ancestors().Any(static frame =>
                frame.Source is CardModel { Type: CardType.Attack, TargetType: TargetType.RandomEnemy }))
        {
            return null;
        }

        if (!_damageLines.TryGetValue(receiver, out var lines))
        {
            lines = [];
            _damageLines.Add(receiver, lines);
        }

        lines.Add(new DamagePredictionLine
        {
            Damage = totalDamage,
            UnblockedDamage = unblockedDamage,
            WasTargetKilled = wasTargetKilled,
            TurnSide = entry.CurrentSide,
            Source = trace.Source
        });
        return entry;
    }

    private CombatPredictionProjection FinalizeProjection()
    {
        var damagePrediction = BuildDamagePrediction();
        var cardHighlights = _cardHighlightSources
            .ToDictionary(pair => pair.Key, pair => new CardHighlight(pair.Value));
        var risk = _history.GetRisk(_relevantEntries);
        if (_causalTips.Build() is { } causalTip)
        {
            _hoverTips.Insert(0, causalTip);
        }

        _hoverTips.AddRange(risk.ToHoverTips());

        return new CombatPredictionProjection(
            _hoverTips,
            damagePrediction,
            cardHighlights,
            risk,
            _projectionTruncated);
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
