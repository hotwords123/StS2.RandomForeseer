using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

using Registry = MethodMirrorRegistry<AbstractModel, AfterAutoPostPlayMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.AfterAutoPostPlayPhaseEntered.
internal static class AfterAutoPostPlayPhaseEnteredMirrors
{
    private static readonly MirrorMethodSpec AfterAutoPostPlayPhaseEntered = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterAutoPostPlayPhaseEntered),
        [typeof(PlayerChoiceContext), typeof(Player)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(
        AbstractModel listener,
        AfterAutoPostPlayMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterAutoPostPlayPhaseEntered);

        registry.Register<HowlFromBeyond>(HandleHowlFromBeyond);
        registry.Register<IAmInvincible>(HandleIAmInvincible);
        registry.Register<SimpletonPower>(HandleSimpletonPower);
        registry.Register<StampedePower>(HandleStampedePower);

        return registry;
    }

    private static void HandleHowlFromBeyond(HowlFromBeyond card, AfterAutoPostPlayMirrorContext context)
    {
        if (context.Player != card.Owner ||
            context.State.GetPlayerCombatState(card.Owner).ExhaustPile.Find(card) is not { } predictedCard)
        {
            return;
        }

        context.Simulator.AutoPlay(predictedCard);
    }

    private static void HandleIAmInvincible(IAmInvincible card, AfterAutoPostPlayMirrorContext context)
    {
        if (context.Player != card.Owner ||
            context.State.GetPlayerCombatState(card.Owner).DrawPile.TopCard?.References(card) is not true)
        {
            return;
        }

        context.Simulator.AutoPlayFromDrawPile(card.Owner, 1, CardPilePosition.Top);
    }

    private static void HandleStampedePower(StampedePower power, AfterAutoPostPlayMirrorContext context)
    {
        if (context.Player.Creature != power.Owner)
        {
            return;
        }

        var hand = context.State.GetPlayerCombatState(context.Player).Hand;

        for (var i = 0; i < context.State.GetPowerAmount(power); i++)
        {
            var candidates = hand.Cards
                .Where(card =>
                    card.Preview.Type == CardType.Attack &&
                    !card.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
                .ToList();
            var card = context.Rng.CombatCardSelection.NextItem(candidates);

            if (card != null)
            {
                context.History.CardsSelected([card]);
                context.Simulator.AutoPlay(card);
            }
        }
    }

    private static void HandleSimpletonPower(SimpletonPower power, AfterAutoPostPlayMirrorContext context)
    {
        if (context.Player.Creature != power.Owner)
        {
            return;
        }

        var hand = context.State.GetPlayerCombatState(context.Player).Hand;
        for (var i = 0; i < context.State.GetPowerAmount(power); i++)
        {
            var cheapest = hand.Cards
                .Where(card => !card.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
                .GroupBy(card => card.Preview.EnergyCost.CostsX
                    ? Really.bigNumber
                    : Math.Max(0, card.GetEnergyCostWithModifiers(context.Simulator)))
                .OrderBy(group => group.Key)
                .FirstOrDefault();
            if (cheapest is null)
            {
                continue;
            }

            var card = context.Rng.CombatCardSelection.NextItem(cheapest);
            if (card is not null)
            {
                context.History.CardsSelected([card]);
                context.Simulator.AutoPlay(card);
            }
        }
    }
}

internal sealed class AfterAutoPostPlayMirrorContext : CombatMirrorContext
{
    public required Player Player { get; init; }
}
