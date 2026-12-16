using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

using Registry = MethodMirrorRegistry<AbstractModel, AfterArrowShotMirrorContext>;

/// <summary>See <see cref="Hook.AfterArrowShot"/>.</summary>
internal static class AfterArrowShotMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterArrowShotMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterArrowShot),
            [typeof(Player), typeof(ArrowSlot), typeof(PlayerChoiceContext), typeof(CardModel)]));
        registry.Register<CoveringFirePower>(HandleCoveringFirePower);
        registry.Register<ShowOffPower>(ShowOffPowerMirrors.AfterArrowShot);
        registry.Register<WhistlingArrows>(HandleWhistlingArrows);
        return registry;
    }

    private static void HandleCoveringFirePower(CoveringFirePower power, AfterArrowShotMirrorContext context)
    {
        // Vanilla grants teammates Block when the owner attempts a shot with a card, even if no arrow is fired.
        if (context.Player.Creature != power.Owner || context.Source is null)
        {
            return;
        }

        foreach (var teammate in context.State.GetTeammatesOf(power.Owner))
        {
            if (teammate.IsPlayer && teammate != power.Owner && context.State.GetCreature(teammate).IsAlive)
            {
                context.Simulator.GainBlock(teammate, context.State.GetPowerAmount(power), ValueProp.Unpowered);
            }
        }
    }

    private static void HandleWhistlingArrows(WhistlingArrows card, AfterArrowShotMirrorContext context)
    {
        if (context.Player == card.Owner && context.Arrow is not null &&
            context.State.FindCard(card) is { } predictedCard &&
            predictedCard.GetPile(context.State)?.Type == PileType.Discard)
        {
            context.Simulator.AddToPileAndRecordMove(predictedCard, PileType.Hand);
        }
    }
}

internal sealed class AfterArrowShotMirrorContext : CombatMirrorContext
{
    public required Player Player { get; init; }

    public required SimArrowSlot? Arrow { get; init; }

    public required PredictedCard? Source { get; init; }
}
