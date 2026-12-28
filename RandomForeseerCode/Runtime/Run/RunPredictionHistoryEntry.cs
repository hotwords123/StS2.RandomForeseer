using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;

namespace RandomForeseer.Runtime.Run;

/// <summary>One occurrence and the active source chain at the time it was recorded.</summary>
internal readonly record struct RunPredictionHistoryEntry(RunPredictionEvent Event, PredictionTraceFrame? Trace);

internal static class RunPredictionHistoryExtensions
{
    extension(IReadOnlyList<RunPredictionHistoryEntry> history)
    {
        /// <summary>Returns the portion of the simulation visible under the selected fair mode setting.</summary>
        /// <remarks>
        /// Apply to the complete history before splitting it by source or pickup order.
        /// Without a save, the simulation must end where the player can inspect the result.
        /// </remarks>
        public IEnumerable<RunPredictionHistoryEntry> GetVisibleHistory(bool fairModeEnabled)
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
    }
}

internal abstract record RunPredictionEvent;

/// <summary>The player can inspect the results so far before continuing.</summary>
internal sealed record PlayerDecisionPoint : RunPredictionEvent;

/// <summary>Reloading will no longer return to the start of this prediction.</summary>
internal sealed record RunSavePoint : RunPredictionEvent;

/// <summary>Scene-specific tips and directives subject to the same visibility rules as other history entries.</summary>
internal sealed record AdditionalHoverTips(params IReadOnlyList<IHoverTip> Tips) : RunPredictionEvent;

/// <summary>A relic added to the inventory, before its pickup effects run.</summary>
internal sealed record RelicObtained(RelicModel Relic) : RunPredictionEvent;

/// <summary>Canonical relics shown as mutually exclusive event options, in display order.</summary>
internal sealed record RelicChoicesGenerated(IReadOnlyList<RelicModel> Relics) : RunPredictionEvent;

/// <summary>A potion successfully placed in the player's inventory.</summary>
internal sealed record PotionProcured(PotionModel Potion) : RunPredictionEvent;

/// <summary>The card after entry modifiers, before effects triggered by joining the deck.</summary>
internal sealed record DeckCardAdded(CardModel Snapshot, bool IsRandom) : RunPredictionEvent;

/// <summary>A detached preview of the deck card immediately after the change.</summary>
internal abstract record DeckCardChanged(CardModel Snapshot) : RunPredictionEvent;

internal sealed record DeckCardUpgraded(CardModel Snapshot) : DeckCardChanged(Snapshot);

internal sealed record DeckCardDowngraded(CardModel Snapshot) : DeckCardChanged(Snapshot);

internal sealed record DeckCardEnchanted(CardModel Snapshot) : DeckCardChanged(Snapshot);

/// <summary>The original deck card and its replacement after entry modifiers.</summary>
internal sealed record DeckCardTransformed(CardModel Original, CardModel Snapshot) : DeckCardChanged(Snapshot);

/// <summary>Alternatives at a pending transform selection. No deck change has been applied.</summary>
/// <remarks>At least one candidate, with the same number of pick positions for every candidate.</remarks>
internal sealed record DeckTransformChoicesGenerated(IReadOnlyList<DeckTransformChoice> Choices) : RunPredictionEvent;

/// <summary>A specific card the player can remove or reroll.</summary>
internal sealed record DeckRemovalOffered(CardModel Card) : RunPredictionEvent;

/// <summary>A manual removal whose targets are not yet known.</summary>
internal sealed record DeckRemovalPending : RunPredictionEvent;

internal sealed record DeckUpgradePending : RunPredictionEvent;

internal enum DeckCardChoiceScreen
{
    ChooseACard,
    SimpleGrid,
    ChooseABundle,
    EventOption
}

/// <summary>Cards offered for addition to the deck, in display order. ChooseABundle records one entry per bundle.</summary>
internal sealed record DeckCardChoicesGenerated(
    DeckCardChoiceScreen Screen,
    IReadOnlyList<CardModel> Cards) : RunPredictionEvent;

/// <summary>One offered set of card alternatives, in display order, before a player makes a choice.</summary>
/// <remarks>The list captures membership. Its cards belong to the prediction and may still be mutable.</remarks>
internal sealed record CardRewardOffered(IReadOnlyList<CardModel> Cards) : RunPredictionEvent;

/// <summary>A potion offered on a reward page, before any change to the player's potion slots.</summary>
internal sealed record PotionRewardOffered(PotionModel Potion) : RunPredictionEvent;

/// <summary>Keep the offered instance to identify a later claim and its snapshot for display.</summary>
internal sealed record RelicRewardOffered(RelicModel Relic, RelicModel Snapshot) : RunPredictionEvent;
