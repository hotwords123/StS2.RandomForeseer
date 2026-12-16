using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

/// <summary>See <see cref="Hook.AfterArrowShot"/>.</summary>
internal static class AfterArrowShotMirrors
{
    private static readonly MethodMirrorRegistry<AbstractModel, AfterArrowShotMirrorContext> Registry = new(
        MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterArrowShot),
            [typeof(Player), typeof(ArrowSlot), typeof(PlayerChoiceContext), typeof(CardModel)]));

    public static void Invoke(AbstractModel listener, AfterArrowShotMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }
}

internal sealed class AfterArrowShotMirrorContext : CombatMirrorContext
{
    public required Player Player { get; init; }

    public required SimArrowSlot? Arrow { get; init; }

    public required PredictedCard? Source { get; init; }
}
