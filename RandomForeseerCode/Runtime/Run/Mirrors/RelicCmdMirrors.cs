using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RelicCmd"/> on the copied run.</summary>
internal static class RelicCmdMirrors
{
    /// <summary>Mirrors <see cref="RelicCmd.Obtain{T}(Player)"/>.</summary>
    public static T Obtain<T>(RunContext context, Player player) where T : RelicModel =>
        (T)Obtain(context, ModelDb.Relic<T>().ToMutable(), player);

    /// <summary>Mirrors <see cref="RelicCmd.Obtain(RelicModel, Player, int)"/>.</summary>
    /// <remarks>Supply an unclaimed mutable relic from this prediction. Only registered pickup effects run.</remarks>
    public static RelicModel Obtain(RunContext context, RelicModel relic, Player player, int index = -1)
    {
        if (player.RunState != context.RunState)
        {
            throw context.Unsupported("Relic acquisition requires a prediction player.");
        }

        // Even a silent Player.AddRelicInternal subscribes to Flashed. RelicObtained callbacks
        // that update already displayed card rewards are outside the current pickup prediction.
        relic.Owner = player;
        if (index == -1)
        {
            player._relics.Add(relic);
        }
        else
        {
            player._relics.Insert(index, relic);
        }

        if (!relic.IsStackable)
        {
            player.RelicGrabBag.Remove(relic);
            context.RunState.SharedRelicGrabBag.Remove(relic);
        }

        relic.FloorAddedToDeck = context.RunState.TotalFloor;
        context.Record(new RelicObtained(relic));
        AfterObtainedMirrors.AfterObtained(relic, context);
        return relic;
    }
}
