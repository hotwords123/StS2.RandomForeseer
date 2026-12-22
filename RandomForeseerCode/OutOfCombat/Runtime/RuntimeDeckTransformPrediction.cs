using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>All replacement positions for the cards shown when one selection screen opens.</summary>
internal sealed class RuntimeDeckTransformPrediction(
    IReadOnlyDictionary<CardModel, IReadOnlyList<CardModel>> replacements) : IDeckTransformPreviewPredictor
{
    private readonly Dictionary<CardModel, CardTransformation> _transformations = [];

    public static bool TryCreate(
        IReadOnlyList<CardModel> cards,
        int maxSelect,
        Rng realRng,
        bool upgradePreview,
        [NotNullWhen(true)] out RuntimeDeckTransformPrediction? predictor)
    {
        return RunPrediction.TryWithRuntime<RuntimeDeckTransformPrediction>(
            cards[0].Owner.RunState,
            "deck_transform_prediction",
            "initialize",
            context =>
            {
                var choices = DeckTransformPreview.Calculate(
                    context,
                    [.. cards.Select(context.GetClone)],
                    maxSelect,
                    context.CopyRng(realRng),
                    upgradePreview);

                // The screen looks up live originals. Only replacements come from the prediction.
                Dictionary<CardModel, IReadOnlyList<CardModel>> results = [];
                for (var i = 0; i < cards.Count; i++)
                {
                    results.Add(cards[i], choices[i].Replacements);
                }

                return new RuntimeDeckTransformPrediction(results);
            },
            out predictor);
    }

    public IReadOnlyList<IHoverTip> GetHoverTips(CardModel card, HashSet<CardModel> selectedCards) =>
        DeckTransformPrediction.CreateHoverTips(card, selectedCards, replacements[card]);

    public void PreparePreview(IEnumerable<CardModel> selectedCards)
    {
        _transformations.Clear();
        var position = 0;
        foreach (var original in selectedCards)
        {
            _transformations.Add(original, new CardTransformation(original, replacements[original][position++]));
        }
    }

    public CardTransformation GetTransformation(CardModel original) => _transformations[original];
}
