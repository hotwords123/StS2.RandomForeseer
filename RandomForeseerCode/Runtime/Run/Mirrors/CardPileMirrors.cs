using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardPileMirrors
{
    /// <summary>Mirrors <see cref="CardPile.AddInternal"/> for the copied player's deck.</summary>
    public static void AddInternal(RunContext context, CardPile pile, CardModel card, int index = -1)
    {
        card.AssertMutable();
        context.RequirePredictionCard(card);
        if (pile != card.Owner.Deck)
        {
            throw context.Unsupported("Only additions to the card owner's prediction deck are supported.");
        }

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
}
