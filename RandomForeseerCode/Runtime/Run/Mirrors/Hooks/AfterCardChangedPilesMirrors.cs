using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors <see cref="Hook.AfterCardChangedPiles"/> for additions and transformations in the deck.</summary>
internal static class AfterCardChangedPilesMirrors
{
    private delegate void Handler(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy);

    private static readonly MethodMirrorRegistry<Handler> Registry = MirrorRegistry.Define<Handler>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.AfterCardChangedPiles))!,
        static (_, _, _, _, _) => { });

    static AfterCardChangedPilesMirrors()
    {
        Registry.Register<BingBong>(HandleBingBong);
        Registry.Register<Hoarder>(HandleHoarder);

        // Only follow additional deck entries. Current pickup predictions do not depend on
        // the healing counter, HP changes or gold gains (including AfterGoldGained).
        Registry.RegisterIgnored<BookOfFiveRings>();
        Registry.RegisterIgnored<DarkstonePeriapt>();
        Registry.RegisterIgnored<LuckyFysh>();

        // These cards only react to their own movement. Current grants cannot generate either card.
        Registry.RegisterIgnored<SovereignBlade>();
        Registry.RegisterIgnored<SpoilsMap>();
    }

    /// <summary>Mirrors <see cref="Hook.AfterCardChangedPiles"/> outside combat.</summary>
    public static void Invoke(
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            Registry.GetInvoker(listener)(listener, context, card, oldPileType, clonedBy);
        }

        // The only vanilla late listener is a monster in combat.
    }

    private static void HandleBingBong(BingBong relic, RunContext context, CardModel card, AbstractModel? clonedBy)
    {
        if (card.Pile?.Type == PileType.Deck && card.Owner == relic.Owner && clonedBy == null)
        {
            CardPileCmdMirrors.AddToDeck(context, RunStateMirrors.CloneCard(context, card), relic);
        }
    }

    private static void HandleHoarder(
        Hoarder modifier,
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy)
    {
        if (oldPileType != PileType.None || card.Pile?.Type != PileType.Deck || clonedBy != null)
        {
            return;
        }

        for (var i = 0; i < 2; i++)
        {
            CardPileCmdMirrors.AddToDeck(context, RunStateMirrors.CloneCard(context, card), modifier);
        }
    }
}
