using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Projects one prediction history in order, sharing relic deduplication across output lists.</summary>
/// <param name="settings">Controls fair mode and pickup effect visibility.</param>
/// <param name="rootRelic">The simulated relic whose own tip is already shown by the caller.</param>
internal sealed class RunPredictionProjector(ModSettings settings, RelicModel? rootRelic = null)
{
    private List<RelicModel>? _shownRelics = rootRelic == null ? null : [rootRelic];

    /// <summary>Projects a complete history up to the fair mode cutoff.</summary>
    public List<IHoverTip> Project(IReadOnlyList<RunPredictionHistoryEntry> history)
    {
        List<IHoverTip> tips = [];
        foreach (var entry in history.GetFairModeHistory(settings.FairModeEnabled))
        {
            ProjectEntry(entry, tips);
        }

        return tips;
    }

    /// <summary>Appends one entry from a history already clipped for fair mode.</summary>
    public void ProjectEntry(RunPredictionHistoryEntry entry, List<IHoverTip> tips)
    {
        if (!ShouldShowEffect(entry.Trace))
        {
            return;
        }

        // Event options also have a trace, but only relics have source icons here.
        var source = entry.Trace?.Source as RelicModel;
        switch (entry.Event)
        {
            // Entry modifiers can change a known grant. Copies repeat the original result.
            case DeckCardAdded added and
                ({ Kind: DeckCardAdditionKind.Random } or { Kind: DeckCardAdditionKind.Fixed, IsModified: true }):
                tips.Add(PredictionHoverTipFactory.Card(added.Snapshot, source: source));
                break;

            case DeckCardChanged change:
                tips.Add(PredictionHoverTipFactory.Card(change.Snapshot, source: source));
                break;

            case DeckTransformChoicesGenerated transforms:
                AddTransformChoices(tips, transforms.ReplacementsById, source);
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
            case RelicObtained obtained when _shownRelics?.Contains(obtained.Relic) != true:
                tips.Add(PredictionHoverTipFactory.Relic(obtained.Relic));
                break;

            case RelicRewardOffered offer:
                (_shownRelics ??= []).Add(offer.Relic);
                tips.Add(PredictionHoverTipFactory.Relic(offer.Snapshot));
                break;
        }
    }

    private bool ShouldShowEffect(PredictionTraceFrame? frame)
    {
        for (; frame != null; frame = frame.Parent)
        {
            if (frame.Source is not RelicModel relic)
            {
                continue;
            }

            switch (frame.Invocation.Method?.Name)
            {
                // The grant precedes its own AfterObtained frame. Nested effects require
                // every enclosing pickup to be visible.
                case nameof(RelicModel.AfterObtained) when
                    RuntimeRelicPickupPrediction.IsSimulationOnly(relic) ||
                    !settings.AllowsRelicPickupPrediction(relic):

                // Simulate the whole party, but show only the event owner's combat-end effects.
                case nameof(AbstractModel.AfterCombatEnd) when frame.Parent is
                {
                    Invocation.Action: PredictionActionKind.EventOption,
                    Source: EventModel eventModel
                } && relic.Owner != eventModel.Owner:
                    return false;
            }
        }

        return true;
    }

    private static void AddTransformChoices(
        List<IHoverTip> tips,
        IReadOnlyDictionary<ModelId, IReadOnlyList<CardModel>> replacementsById,
        RelicModel? source)
    {
        var count = replacementsById.Values.FirstOrDefault()?.Count ?? 0;
        for (var position = 0; position < count; position++)
        {
            var cards = replacementsById.Values
                .Select(replacements => replacements[position])
                .DistinctBy(card => card.Id)
                .ToArray();
            tips.Add(PredictionHoverTipFactory.CardBundle(cards, PredictionCardBundleKind.Transform, source: source));
        }
    }
}
