using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors <see cref="Hook"/> for new cards entering the deck outside combat.</summary>
internal static class DeckCardHookMirrors
{
    private delegate void AfterHook(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy);

    private static readonly MethodMirrorRegistry<AfterHook> After = MirrorRegistry.Define<AfterHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.AfterCardChangedPiles))!,
        static (_, _, _, _, _) => { });

    static DeckCardHookMirrors()
    {
        After.Register<BingBong>(HandleBingBong);
        After.Register<Hoarder>(HandleHoarder);

        // Only follow additional deck entries. Current pickup predictions do not depend on
        // the healing counter, HP changes or gold gains (including AfterGoldGained).
        After.RegisterIgnored<BookOfFiveRings>();
        After.RegisterIgnored<DarkstonePeriapt>();
        After.RegisterIgnored<LuckyFysh>();

        // These cards only react to their own movement. Current grants cannot generate either card.
        After.RegisterIgnored<SovereignBlade>();
        After.RegisterIgnored<SpoilsMap>();
    }

    /// <summary>Mirrors <see cref="Hook.ModifyCardBeingAddedToDeck"/>.</summary>
    public static CardModel ModifyCardBeingAddedToDeck(
        RunContext context,
        CardModel card,
        out List<AbstractModel> modifyingModels)
    {
        // The eggs and Fresnel Lens clone the incoming card before it has a pile.
        modifyingModels = [];
        foreach (var listener in context.IterateHookListeners())
        {
            if (listener.TryModifyCardBeingAddedToDeck(card, out var replacement) && replacement != null)
            {
                modifyingModels.Add(listener);
                card = replacement;
            }
        }

        foreach (var listener in context.IterateHookListeners())
        {
            if (listener.TryModifyCardBeingAddedToDeckLate(card, out var replacement) && replacement != null)
            {
                modifyingModels.Add(listener);
                card = replacement;
            }
        }

        return card;
    }

    /// <summary>Mirrors <see cref="Hook.AfterCardChangedPiles"/> for additions and transformations in the deck.</summary>
    public static void AfterCardChangedPiles(
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            After.GetInvoker(listener)(listener, context, card, oldPileType, clonedBy);
        }

        // The only vanilla late listener is a monster in combat.
    }

    private static void HandleBingBong(BingBong relic, RunContext context, CardModel card, AbstractModel? clonedBy)
    {
        if (card.Owner == relic.Owner && clonedBy == null)
        {
            CardPileCmdMirrors.AddToDeck(context, context.CloneCard(card), relic);
        }
    }

    private static void HandleHoarder(
        Hoarder modifier,
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy)
    {
        if (oldPileType != PileType.None || clonedBy != null)
        {
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            CardPileCmdMirrors.AddToDeck(context, context.CloneCard(card), modifier);
        }
    }
}
