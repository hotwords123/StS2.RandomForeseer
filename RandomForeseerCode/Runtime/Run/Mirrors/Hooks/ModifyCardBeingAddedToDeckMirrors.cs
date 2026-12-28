using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors <see cref="Hook.ModifyCardBeingAddedToDeck"/>.</summary>
internal static class ModifyCardBeingAddedToDeckMirrors
{
    private delegate bool Handler(
        AbstractModel listener,
        RunContext context,
        CardModel card,
        out CardModel? newCard);

    private static readonly MethodMirrorRegistry<Handler> Modify = MirrorRegistry.Define<Handler>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardBeingAddedToDeck))!,
        NoModification);

    private static readonly MethodMirrorRegistry<Handler> ModifyLate = MirrorRegistry.Define<Handler>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardBeingAddedToDeckLate))!,
        NoModification);

    static ModifyCardBeingAddedToDeckMirrors()
    {
        // Mutually exclusive card and bundle previews share one context.
        // Before registering a stateful modifier in either phase, isolate its counters and RNG
        // so one preview cannot consume effects needed by other candidates or later pickups.
        RegisterModifier<FrozenEgg>();
        RegisterModifier<MoltenEgg>();
        RegisterModifier<ToxicEgg>();
        RegisterModifier<FresnelLens>();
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
    public static CardModel Invoke(
        RunContext context,
        CardModel card,
        out List<AbstractModel> modifyingModels)
    {
        modifyingModels = [];
        Apply(Modify, modifyingModels);
        Apply(ModifyLate, modifyingModels);
        return card;

        void Apply(MethodMirrorRegistry<Handler> registry, List<AbstractModel> applied)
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
}
