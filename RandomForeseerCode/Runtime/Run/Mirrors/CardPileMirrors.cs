using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardPileMirrors
{
    /// <summary>Mirrors <see cref="CardPile.AddInternal"/> for the copied player's deck.</summary>
    public static void AddInternal(RunContext context, CardPile pile, CardModel card, int index = -1)
    {
        RequirePredictionDeck(context, pile, card);
        if (pile._cards.Contains(card))
        {
            throw new InvalidOperationException($"Card pile already contains {card.Id}.");
        }

        // State tracker subscriptions and arrow slot grants only apply to combat piles.
        if (index >= 0)
        {
            pile._cards.Insert(index, card);
        }
        else
        {
            pile._cards.Add(card);
        }
    }

    /// <summary>Mirrors <see cref="CardPile.RemoveInternal"/> for the copied player's deck.</summary>
    public static void RemoveInternal(RunContext context, CardPile pile, CardModel card)
    {
        RequirePredictionDeck(context, pile, card);
        if (!pile._cards.Remove(card))
        {
            throw new InvalidOperationException($"Card pile does not contain {card.Id}.");
        }
    }

    private static void RequirePredictionDeck(RunContext context, CardPile pile, CardModel card)
    {
        card.AssertMutable();
        context.RequirePredictionCard(card);
        if (pile != card.Owner.Deck)
        {
            throw context.Unsupported("Only the card owner's prediction deck is supported.");
        }
    }
}
