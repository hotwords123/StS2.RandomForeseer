using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class AutoPlayCardMirrors
{
    public static void HavocOnPlay(Havoc card, CardOnPlayMirrorContext context)
    {
        context.Simulator.AutoPlayFromDrawPile(card.Owner, 1, CardPilePosition.Top, forceExhaust: true);
    }

    public static void CascadeOnPlay(Cascade card, CardOnPlayMirrorContext context)
    {
        var count = context.ResolveEnergyXValue() + (card.IsUpgraded ? 1 : 0);
        context.Simulator.AutoPlayFromDrawPile(card.Owner, count, CardPilePosition.Top);
    }

    public static void EidolonOnPlay(Eidolon card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.ExhaustPile.Cards
            .Where(predicted =>
            {
                var keywords = predicted.GetKeywords(context.Simulator);
                return keywords.Contains(CardKeyword.Ethereal) && !keywords.Contains(CardKeyword.Unplayable);
            })
            .ToArray();

        foreach (var cardToPlay in cards)
        {
            context.Simulator.AutoPlay(cardToPlay);
        }
    }

    public static void KnifeTrapOnPlay(KnifeTrap card, CardOnPlayMirrorContext context)
    {
        var shivs = context.OwnerState.ExhaustPile.Cards
            .Where(predicted => predicted.Preview.Tags.Contains(CardTag.Shiv))
            .ToArray();

        foreach (var shiv in shivs)
        {
            if (card.IsUpgraded)
            {
                context.Simulator.Upgrade(shiv);
            }

            context.Simulator.AutoPlay(shiv, context.Target);
        }
    }
}
