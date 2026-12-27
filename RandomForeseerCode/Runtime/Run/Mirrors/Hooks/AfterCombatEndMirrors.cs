using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors the predictable run effects of <see cref="Hook.AfterCombatEnd"/>.</summary>
internal static class AfterCombatEndMirrors
{
    private delegate void Handler(AbstractModel listener, RunContext context);

    private static readonly MethodMirrorRegistry<Handler> Registry = MirrorRegistry.Define<Handler>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.AfterCombatEnd))!,
        static (_, _) => { });

    static AfterCombatEndMirrors()
    {
        Registry.Register<FishingRod>(HandleFishingRod);
        Registry.Register<PaelsTooth>(HandlePaelsTooth);
    }

    /// <summary>Assumes victory in a monster encounter, including one without room rewards.</summary>
    public static void AfterMonsterCombatEnd(RunContext context)
    {
        // Preserve relic order on the run copy. Combat powers such as ImprovementPower depend on
        // actual plays. We omit unrelated counters, HP changes, Guilty removal and Toy Box melting.
        // War Hammer and Sword of Stone only trigger on elite victories.
        foreach (var listener in context.IterateHookListeners())
        {
            if (Registry.TryGetRegisteredInvoker(listener, out var handler))
            {
                handler(listener, context);
            }
        }
    }

    private static void HandleFishingRod(FishingRod relic, RunContext context)
    {
        relic._combatsSeen++;
        if (relic.CombatsSeen % relic.DynamicVars[FishingRod._combatsKey].IntValue != 0)
        {
            return;
        }

        var player = relic.Owner;
        var candidates = player.Deck.Cards.Where(candidate => candidate.IsUpgradable);
        if (player.PlayerRng.NonCombatGeneration.NextItem(candidates) is { } card)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }

    private static void HandlePaelsTooth(PaelsTooth relic, RunContext context)
    {
        var player = relic.Owner;
        if (player.Creature.IsDead || player.PlayerRng.Rewards.NextItem(relic.SerializableCards) is not { } saved)
        {
            return;
        }

        var card = CardModel.FromSerializable(saved);
        context.RunState.AddCard(card, player);
        if (card.IsUpgradable)
        {
            CardCmdMirrors.Upgrade(context, card);
        }

        // The return is visible once, after the upgrade and any deck-entry modifiers.
        CardPileCmdMirrors.AddToDeck(context, card, isRandom: true);
        relic.SerializableCards.Remove(saved);
        relic._status = relic.SerializableCards.Count == 0 ? RelicStatus.Disabled : RelicStatus.Normal;
    }
}
