using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.Data;

namespace RandomForeseer.OutOfCombat;

/// <summary>
/// Resolves an active deck-transform source into its exact preview RNG and presentation rules.
/// </summary>
internal sealed class DeckTransformPrediction(Rng realRng, bool upgradePreview = false)
{
    public static bool TryResolve(
        DeckTransformPredictionSource source,
        [NotNullWhen(true)] out DeckTransformPrediction? prediction)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.DeckTransformPredictionEnabled)
        {
            prediction = null;
            return false;
        }

        prediction = source switch
        {
            DeckTransformPredictionSource.Relic { Model: Astrolabe relic }
                when IsPredictionAllowedForRelic(settings, relic) =>
                new DeckTransformPrediction(relic.Owner.PlayerRng.Transformations, upgradePreview: true),

            DeckTransformPredictionSource.Relic { Model: NewLeaf relic }
                when IsPredictionAllowedForRelic(settings, relic) =>
                new DeckTransformPrediction(relic.Owner.PlayerRng.Transformations),

            DeckTransformPredictionSource.Event
            {
                Model: AromaOfChaos eventModel,
                Option.TextKey: "AROMA_OF_CHAOS.pages.INITIAL.options.LET_GO"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.Event
            {
                Model: EndlessConveyor eventModel,
                Option.TextKey: "ENDLESS_CONVEYOR.pages.ALL.options.JELLY_LIVER"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.Event
            {
                Model: MorphicGrove eventModel,
                Option.TextKey: "MORPHIC_GROVE.pages.INITIAL.options.GROUP"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.Event
            {
                Model: Symbiote eventModel,
                Option.TextKey: "SYMBIOTE.pages.INITIAL.options.KILL_WITH_FIRE"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.Event
            {
                Model: Trial eventModel,
                Option.TextKey: "TRIAL.pages.NONDESCRIPT.options.INNOCENT"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.Event
            {
                Model: WhisperingHollow eventModel,
                Option.TextKey: "WHISPERING_HOLLOW.pages.INITIAL.options.HUG"
            } => new DeckTransformPrediction(eventModel.Rng),

            DeckTransformPredictionSource.BlitzMerchant { Entry: var entry }
                when settings.BlitzMerchantPredictionEnabled =>
                new DeckTransformPrediction(entry.Player.PlayerRng.Transformations),

            _ => null
        };

        return prediction is not null;
    }

    // Carry the resolved source to ShowScreen through the delegate target, preserving vanilla's default behavior.
    public CardTransformation DefaultTransformation(CardModel card) => new(card);

    /// <summary>Chooses one predictor for the nonempty list passed to the selection screen.</summary>
    public IDeckTransformPreviewPredictor CreatePredictor(IReadOnlyList<CardModel> cards, int maxSelect)
    {
        return Runtime.RuntimeDeckTransformPrediction.TryCreate(
            cards,
            maxSelect,
            realRng,
            upgradePreview,
            out var predictor)
            ? predictor
            : new DeckTransformPreviewPredictor(maxSelect, realRng, upgradePreview);
    }

    public static IReadOnlyList<IHoverTip> CreateHoverTips(
        CardModel card,
        HashSet<CardModel> selectedCards,
        IReadOnlyList<CardModel> replacements)
    {
        var isSelected = selectedCards.Contains(card);
        var selection = selectedCards;
        if (!isSelected)
        {
            // Vanilla can reuse a deselected slot before the remaining picks. For vanilla's small sets,
            // .NET 9 copies the slots and free list with the same comparer. Sparse sets may be rebuilt,
            // and HashSet does not guarantee this layout across runtime versions.
            selection = new HashSet<CardModel>(selectedCards, selectedCards.Comparer);
            selection.Add(card);
        }

        var position = selection.TakeWhile(candidate => candidate != card).Count();
        return TransformPrediction.CreateHoverTips(replacements, position, isSelected);
    }

    private static bool IsPredictionAllowedForRelic(ModSettings settings, RelicModel relic)
    {
        return settings.Allows(PredictionFairness.UnfairInSingleplayer) ||
               RewardPagePredictionContext.HasOtherPendingReward(relic.Owner);
    }
}

/// <summary>
/// Predicts hover and confirmation previews for one deck-transform selection screen.
/// </summary>
internal interface IDeckTransformPreviewPredictor
{
    IReadOnlyList<IHoverTip> GetHoverTips(CardModel card, HashSet<CardModel> selectedCards);

    /// <summary>
    /// Snapshots results in selection order each time the confirmation preview opens.
    /// </summary>
    void PreparePreview(IEnumerable<CardModel> selectedCards);

    /// <summary>
    /// Returns a prepared result without consuming RNG when observers re-enumerate the preview.
    /// </summary>
    CardTransformation GetTransformation(CardModel original);
}

internal sealed class DeckTransformPreviewPredictor(int maxSelect, Rng realRng, bool upgradePreview = false)
    : IDeckTransformPreviewPredictor
{
    private readonly TransformPrediction _prediction = new(
        maxSelect,
        isInCombat: false,
        mapReplacement: upgradePreview ? CardPreviewUtils.CreateUpgradedCard : null);

    private readonly Dictionary<CardModel, CardTransformation> _transformations = [];

    public void PreparePreview(IEnumerable<CardModel> selectedCards)
    {
        var previewRng = realRng.Clone();
        _transformations.Clear();

        foreach (var original in selectedCards)
        {
            var predicted = _prediction.PredictNext(original, previewRng);
            _transformations.Add(original, new CardTransformation(original, predicted));
        }
    }

    public IReadOnlyList<IHoverTip> GetHoverTips(CardModel card, HashSet<CardModel> selectedCards)
    {
        var replacements = _prediction.PredictReplacements(card, realRng.Clone());
        return DeckTransformPrediction.CreateHoverTips(card, selectedCards, replacements);
    }

    public CardTransformation GetTransformation(CardModel original) => _transformations[original];
}
