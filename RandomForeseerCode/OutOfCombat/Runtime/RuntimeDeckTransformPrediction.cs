using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>All replacement positions for the cards shown when one selection screen opens.</summary>
internal sealed class RuntimeDeckTransformPrediction(
    IReadOnlyDictionary<ModelId, IReadOnlyList<CardModel>> replacementsById) : IDeckTransformPreviewPredictor
{
    private readonly Dictionary<CardModel, CardTransformation> _transformations = [];

    public static bool TryCreate(
        IReadOnlyList<CardModel> cards,
        int maxSelect,
        Rng realRng,
        bool upgradePreview,
        [NotNullWhen(true)] out RuntimeDeckTransformPrediction? predictor)
    {
        return RunPrediction.TryWithRuntime(
            cards[0].Owner.RunState,
            "deck_transform_prediction",
            "initialize",
            context =>
            {
                var replacements = DeckTransformPreview.Calculate(
                    context,
                    cards.Select(context.GetClone),
                    maxSelect,
                    context.CopyRng(realRng),
                    upgradePreview);

                return new RuntimeDeckTransformPrediction(replacements);
            },
            out predictor);
    }

    public IReadOnlyList<IHoverTip> GetHoverTips(CardModel card, HashSet<CardModel> selectedCards) =>
        replacementsById.TryGetValue(card.Id, out var replacements)
            ? DeckTransformPrediction.CreateHoverTips(card, selectedCards, replacements)
            : [];

    public void PreparePreview(IEnumerable<CardModel> selectedCards)
    {
        _transformations.Clear();
        var position = 0;
        foreach (var original in selectedCards)
        {
            var transformation = replacementsById.TryGetValue(original.Id, out var replacements)
                ? new CardTransformation(original, replacements[position])
                : new CardTransformation(original);
            _transformations.Add(original, transformation);
            position++;
        }
    }

    public CardTransformation GetTransformation(CardModel original) => _transformations[original];
}
