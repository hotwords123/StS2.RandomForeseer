using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Builds tips from the selected history in simulation order, within the current prediction attempt.</summary>
internal static class RunPredictionProjector
{
    public static IReadOnlyList<IHoverTip> Project(IEnumerable<RunPredictionHistoryEntry> history)
    {
        List<IHoverTip> tips = [];
        foreach (var entry in history)
        {
            switch (entry.Event)
            {
                // Fixed grants already have vanilla tips. Copies repeat the original draw.
                case DeckCardAdded { IsRandom: true } added:
                    tips.Add(PredictionHoverTipFactory.Card(added.Snapshot));
                    break;

                case DeckCardChanged change:
                    tips.Add(PredictionHoverTipFactory.Card(change.Snapshot));
                    break;

                case CardsGenerated generated:
                    tips.AddRange(generated.Cards.ToPredictionHoverTips());
                    break;

                case CardGroupsGenerated selection:
                    var kind = selection.ChooseWholeGroup
                        ? PredictionCardBundleKind.ScrollBoxes
                        : PredictionCardBundleKind.Regular;
                    tips.AddRange(selection.Groups.ToPredictionCardBundleHoverTips(kind));
                    break;

                case CardRewardOffered { Cards.Count: > 0 } offer:
                    tips.Add(PredictionHoverTipFactory.CardBundle(offer.Cards));
                    break;

                case PotionProcured procured:
                    tips.Add(PredictionHoverTipFactory.Potion(procured.Potion));
                    break;

                case PotionRewardOffered offer:
                    tips.Add(PredictionHoverTipFactory.Potion(offer.Potion));
                    break;

                case RelicObtained obtained:
                    tips.Add(PredictionHoverTipFactory.Relic(obtained.Relic));
                    break;

                case RelicRewardOffered offer:
                    tips.Add(PredictionHoverTipFactory.Relic(offer.Relic));
                    break;
            }
        }

        return tips;
    }
}
