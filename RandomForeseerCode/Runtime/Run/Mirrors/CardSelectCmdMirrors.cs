using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardSelectCmdMirrors
{
    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForUpgrade"/> for a fixed number of picks.</summary>
    /// <remarks>Records an unresolved choice and returns no cards when the targets are uncertain.</remarks>
    public static IReadOnlyList<CardModel> FromDeckForUpgrade(RunContext context, Player player, int count)
    {
        context.RequirePredictionPlayer(player);
        var cards = player.Deck.Cards.Where(card => card.IsUpgradable).ToList();
        if (context.PendingDeckChoice != null || cards.Count > count)
        {
            context.Record(new DeckUpgradePending());
            return [];
        }

        return cards;
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForRemoval"/> for a fixed number of unfiltered picks.</summary>
    /// <remarks>Records an unresolved choice and returns no cards when the targets are uncertain.</remarks>
    public static IReadOnlyList<CardModel> FromDeckForRemoval(RunContext context, Player player, int count)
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
        if (context.PendingDeckChoice != null || cards.Count > count)
        {
            context.Record(new DeckRemovalPending());
            return [];
        }

        return cards;
    }

    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForTransformation"/> for a fixed number of picks.</summary>
    /// <remarks>
    /// When <paramref name="isSelectionDetermined"/> is true, all returned cards are selected in deck order.
    /// Otherwise the result contains candidates only, including eligible cards the player might still take.
    /// Each candidate can occupy any pick position if it can appear in a deck with more eligible cards
    /// than picks. Smaller decks auto-select in deck order. The union alone cannot recover those positions
    /// or tell which candidates can be selected together.
    /// </remarks>
    public static IReadOnlyList<CardModel> FromDeckForTransformation(
        RunContext context,
        Player player,
        int count,
        out bool isSelectionDetermined)
    {
        context.RequirePredictionPlayer(player);
        var candidates = player.Deck.Cards
            .Where(card => card.Type != CardType.Quest && card.IsTransformable)
            .ToList();
        var deckCandidateCount = candidates.Count;
        if (context.PendingDeckChoice is { PossibleAdditions.Count: > 0 } pending)
        {
            // Outside a pile IsTransformable allows Eternal cards. Check their eligibility in the deck.
            var additions = pending.PossibleAdditions.Where(card => card.Type != CardType.Quest && card.IsRemovable);
            candidates.AddRange(additions);
        }

        isSelectionDetermined = deckCandidateCount <= count && candidates.Count == deckCandidateCount;
        return candidates;
    }
}
