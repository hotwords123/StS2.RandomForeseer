using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardSelectCmdMirrors
{
    /// <summary>Mirrors <see cref="CardSelectCmd.FromChooseACardScreen"/> until the player chooses or skips.</summary>
    public static void FromChooseACardScreen(RunContext context, IReadOnlyList<CardModel> cards)
    {
        if (cards.Count > 0)
        {
            RecordChoices(context, new DeckCardChoicesGenerated(cards));
        }
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromSimpleGridForRewards"/>.</summary>
    /// <remarks>
    /// Groups preserve display order within a single grid. Returns only automatically selected cards.
    /// A manual choice leaves all candidates in history for the player to resolve.
    /// </remarks>
    public static IReadOnlyList<CardModel> FromSimpleGridForRewards(
        RunContext context,
        IReadOnlyList<IReadOnlyList<CardCreationResult>> groups,
        CardSelectorPrefs prefs)
    {
        var count = groups.Sum(group => group.Count);
        if (!OpensSelectionScreen(count, prefs))
        {
            return [.. groups.SelectMany(group => group).Select(result => result.Card)];
        }

        var choices = groups.Select(group => group.Select(result => result.Card).ToArray()).ToArray();
        RecordChoices(context, new DeckCardChoicesGenerated(choices));
        return [];
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromChooseABundleScreen"/> until the player chooses a bundle.</summary>
    public static void FromChooseABundleScreen(RunContext context, IReadOnlyList<IReadOnlyList<CardModel>> bundles)
    {
        if (bundles.Count > 0)
        {
            RecordChoices(context, new DeckCardChoicesGenerated(bundles, ChooseWholeGroup: true));
        }
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForUpgrade"/>.</summary>
    /// <remarks>Records an unresolved choice and returns no cards when the targets are uncertain.</remarks>
    public static IReadOnlyList<CardModel> FromDeckForUpgrade(RunContext context, Player player, CardSelectorPrefs prefs)
    {
        context.RequirePredictionPlayer(player);
        var cards = player.Deck.Cards.Where(card => card.IsUpgradable).ToList();
        return ResolveDeckSelection(context, cards, prefs, new DeckUpgradePending());
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForRemoval"/> without an additional filter.</summary>
    /// <remarks>Records an unresolved choice and returns no cards when the targets are uncertain.</remarks>
    public static IReadOnlyList<CardModel> FromDeckForRemoval(RunContext context, Player player, CardSelectorPrefs prefs)
    {
        context.RequirePredictionPlayer(player);
        // CardSelectCmd.FromDeckForRemoval calls FromDeckGeneric, which checks if player is dead.
        if (player.Creature.IsDead)
        {
            return [];
        }

        var cards = player.Deck.Cards
            .Where(card => card.IsRemovable)
            .OrderByDescending(card => card.Type == CardType.Curse)
            .ToList();
        return ResolveDeckSelection(context, cards, prefs, new DeckRemovalPending());
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForTransformation"/>.</summary>
    /// <remarks>
    /// When <paramref name="isSelectionDetermined"/> is true, all returned cards are selected in deck order.
    /// Otherwise the result contains candidates only, including eligible cards the player might still take.
    /// Manual selection allows any pick order. Automatic selection follows deck order.
    /// The union of candidates alone cannot recover pick positions or which cards can coexist.
    /// </remarks>
    public static IReadOnlyList<CardModel> FromDeckForTransformation(
        RunContext context,
        Player player,
        CardSelectorPrefs prefs,
        out bool isSelectionDetermined)
    {
        context.RequirePredictionPlayer(player);
        var candidates = player.Deck.Cards
            .Where(card => card.Type != CardType.Quest && card.IsTransformable)
            .ToList();
        var deckCandidateCount = candidates.Count;

        // An unresolved addition alone cannot establish that the selection screen opens.
        // The vanilla preview cycles through possibilities. Actual replacements follow confirmation.
        var opensScreen = OpensSelectionScreen(deckCandidateCount, prefs);
        if (opensScreen)
        {
            context.Record(new PlayerDecisionPoint());
        }

        if (context.PendingDeckChoice is { PossibleAdditions.Count: > 0 } pending)
        {
            // Outside a pile IsTransformable allows Eternal cards. Check their eligibility in the deck.
            var additions = pending.PossibleAdditions.Where(card => card.Type != CardType.Quest && card.IsRemovable);
            candidates.AddRange(additions);
        }

        isSelectionDetermined = !opensScreen && candidates.Count == deckCandidateCount;
        return candidates;
    }

    private static bool OpensSelectionScreen(int candidateCount, CardSelectorPrefs prefs) =>
        candidateCount > 0 && (prefs.RequireManualConfirmation || candidateCount > prefs.MinSelect);

    private static void RecordChoices(RunContext context, DeckCardChoicesGenerated choices)
    {
        context.Record(choices);
        context.Record(new PlayerDecisionPoint());
    }

    private static IReadOnlyList<CardModel> ResolveDeckSelection(
        RunContext context,
        IReadOnlyList<CardModel> cards,
        CardSelectorPrefs prefs,
        RunPredictionEvent pending)
    {
        var opensScreen = OpensSelectionScreen(cards.Count, prefs);
        if (!opensScreen && context.PendingDeckChoice == null)
        {
            return cards;
        }

        context.Record(pending);
        if (opensScreen)
        {
            context.Record(new PlayerDecisionPoint());
        }

        return [];
    }
}
