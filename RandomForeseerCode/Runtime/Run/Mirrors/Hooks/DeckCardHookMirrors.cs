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
    private delegate bool ModifyHook(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        out CardModel? newCard);

    private delegate void AfterHook(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        PileType oldPileType,
        AbstractModel? clonedBy);

    private static readonly MethodMirrorRegistry<ModifyHook> Modify = MirrorRegistry.Define<ModifyHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardBeingAddedToDeck))!,
        NoModification);

    private static readonly MethodMirrorRegistry<ModifyHook> ModifyLate = MirrorRegistry.Define<ModifyHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardBeingAddedToDeckLate))!,
        NoModification);

    private static readonly MethodMirrorRegistry<AfterHook> After = MirrorRegistry.Define<AfterHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.AfterCardChangedPiles))!,
        static (_, _, _, _, _) => { });

    static DeckCardHookMirrors()
    {
        // Mutually exclusive transformation previews share one context.
        // Before registering a stateful modifier in either phase, isolate its counters and RNG
        // so one preview cannot consume effects needed by other candidates or later pickups.
        RegisterModifier<FrozenEgg>();
        RegisterModifier<MoltenEgg>();
        RegisterModifier<ToxicEgg>();
        RegisterModifier<FresnelLens>();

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

    private static bool NoModification(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        out CardModel? newCard)
    {
        newCard = null;
        return false;
    }

    private static void RegisterModifier<T>() where T : RelicModel
    {
        Modify.Register<T>(static (T model, CardModel card, out CardModel? newCard) =>
            model.TryModifyCardBeingAddedToDeck(card, out newCard));
    }

    /// <summary>Mirrors <see cref="Hook.ModifyCardBeingAddedToDeck"/>.</summary>
    public static CardModel ModifyCardBeingAddedToDeck(
        RunContext context,
        CardModel card,
        out List<AbstractModel> modifyingModels)
    {
        modifyingModels = [];
        Apply(Modify, modifyingModels);
        Apply(ModifyLate, modifyingModels);
        return card;

        void Apply(MethodMirrorRegistry<ModifyHook> registry, List<AbstractModel> applied)
        {
            foreach (var listener in context.IterateHookListeners())
            {
                var invoke = registry.GetInvoker(listener);
                if (invoke(listener, context, card, out var replacement) && replacement != null)
                {
                    applied.Add(listener);
                    card = replacement;
                }
            }
        }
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
