using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Card;

using Registry = MethodMirrorRegistry<AbstractModel, AfterHandEmptiedMirrorContext>;

/// <summary>Mirrors <see cref="AbstractModel.AfterHandEmptied"/>.</summary>
internal static class AfterHandEmptiedMirrors
{
    private static readonly MirrorMethodSpec AfterHandEmptied = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterHandEmptied),
        [typeof(PlayerChoiceContext), typeof(Player)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterHandEmptiedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterHandEmptied);
        registry.Register<UnceasingTop>(HandleUnceasingTop);
        return registry;
    }

    private static void HandleUnceasingTop(UnceasingTop relic, AfterHandEmptiedMirrorContext context)
    {
        if (context.Player == relic.Owner &&
            UnceasingTop.IsValidPhase(context.State.GetPlayerCombatState(context.Player).Phase))
        {
            context.Simulator.Draw(context.Player, 1);
        }
    }
}

internal sealed class AfterHandEmptiedMirrorContext : CombatMirrorContext
{
    public required Player Player { get; init; }
}
