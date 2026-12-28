using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Builds tips from the selected history in simulation order, within the current prediction attempt.</summary>
internal static class RunPredictionProjector
{
    /// <summary>Builds prediction hover tips in the order the effects were recorded.</summary>
    /// <param name="history">The visible history entries to display.</param>
    /// <param name="rootRelic">
    /// Pass the simulated relic instance if its tip is already shown elsewhere.
    /// This omits its acquisition tip while keeping its pickup effects.
    /// </param>
    public static IReadOnlyList<IHoverTip> Project(
        IEnumerable<RunPredictionHistoryEntry> history,
        RelicModel? rootRelic = null)
    {
        List<IHoverTip> tips = [];
        List<RelicModel> shownRelics = [];
        if (rootRelic != null)
        {
            shownRelics.Add(rootRelic);
        }

        foreach (var entry in history)
        {
            // Event options also have a trace, but only relics have source icons here.
            var source = entry.Trace?.Source as RelicModel;
            switch (entry.Event)
            {
                case AdditionalHoverTips additional:
                    tips.AddRange(additional.Tips);
                    break;

                // Fixed grants already have vanilla tips. Copies repeat the original draw.
                case DeckCardAdded { IsRandom: true } added:
                    tips.Add(PredictionHoverTipFactory.Card(added.Snapshot, source: source));
                    break;

                case DeckCardChanged change:
                    tips.Add(PredictionHoverTipFactory.Card(change.Snapshot, source: source));
                    break;

                case DeckTransformChoicesGenerated transforms:
                    AddTransformChoices(tips, transforms.Choices, source);
                    break;

                case DeckRemovalOffered removal:
                    tips.Add(PredictionHoverTipFactory.Card(removal.Card, source: source));
                    break;

                case DeckCardChoicesGenerated { Screen: DeckCardChoiceScreen.ChooseACard } choices:
                    tips.Add(PredictionHoverTipFactory.CardBundle(choices.Cards, source: source));
                    break;

                case DeckCardChoicesGenerated { Screen: DeckCardChoiceScreen.ChooseABundle } choices:
                    tips.Add(PredictionHoverTipFactory.CardBundle(
                        choices.Cards,
                        PredictionCardBundleKind.ScrollBoxes,
                        source: source));
                    break;

                case DeckCardChoicesGenerated choices:
                    tips.AddRange(choices.Cards.Select(card => PredictionHoverTipFactory.Card(card, source: source)));
                    break;

                case CardRewardOffered { Cards.Count: > 0 } offer:
                    tips.Add(PredictionHoverTipFactory.CardBundle(offer.Cards, source: source));
                    break;

                case PotionProcured procured:
                    tips.Add(PredictionHoverTipFactory.Potion(procured.Potion));
                    break;

                case PotionRewardOffered offer:
                    tips.Add(PredictionHoverTipFactory.Potion(offer.Potion));
                    break;

                case RelicChoicesGenerated choices:
                    tips.AddRange(choices.Relics.ToPredictionHoverTips());
                    break;

                // A simulated claim can follow its own offer. Keep its effects and any other copy.
                case RelicObtained obtained when !shownRelics.Contains(obtained.Relic):
                    tips.Add(PredictionHoverTipFactory.Relic(obtained.Relic));
                    break;

                case RelicRewardOffered offer:
                    shownRelics.Add(offer.Relic);
                    tips.Add(PredictionHoverTipFactory.Relic(offer.Snapshot));
                    break;
            }
        }

        return tips;
    }

    private static void AddTransformChoices(
        List<IHoverTip> tips,
        IReadOnlyList<DeckTransformChoice> choices,
        RelicModel? source)
    {
        var count = choices[0].Replacements.Count;
        for (var position = 0; position < count; position++)
        {
            var cards = choices
                .Select(choice => choice.Replacements[position])
                .DistinctBy(card => card.Id)
                .ToArray();
            tips.Add(PredictionHoverTipFactory.CardBundle(cards, PredictionCardBundleKind.Transform, source: source));
        }
    }
}
