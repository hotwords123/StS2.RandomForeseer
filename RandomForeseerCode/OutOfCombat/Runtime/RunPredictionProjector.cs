using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Builds tips from the selected history in simulation order, within the current prediction attempt.</summary>
internal static class RunPredictionProjector
{
    /// <summary>Filter the complete simulation before splitting it by source or pickup order.</summary>
    /// <remarks>Without a save, the caller must end the simulation where the player can inspect the result.</remarks>
    public static IEnumerable<RunPredictionHistoryEntry> GetVisibleHistory(
        IReadOnlyList<RunPredictionHistoryEntry> history,
        bool fairModeEnabled)
    {
        if (!fairModeEnabled)
        {
            return history;
        }

        var visibleCount = 0;
        for (var i = 0; i < history.Count; i++)
        {
            switch (history[i].Event)
            {
                case PlayerDecisionPoint:
                    visibleCount = i + 1;
                    break;

                case RunSavePoint:
                    return history.Take(visibleCount);
            }
        }

        return history;
    }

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

                case DeckCardChoicesGenerated choices:
                    var kind = choices.ChooseWholeGroup
                        ? PredictionCardBundleKind.ScrollBoxes
                        : PredictionCardBundleKind.Regular;
                    tips.AddRange(choices.Groups.ToPredictionCardBundleHoverTips(kind, source));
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
