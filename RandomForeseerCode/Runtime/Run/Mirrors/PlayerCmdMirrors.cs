using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class PlayerCmdMirrors
{
    /// <summary>Mirrors <see cref="PlayerCmd.GainMaxPotionCount"/>.</summary>
    public static void GainMaxPotionCount(RunContext context, int amount, Player player)
    {
        context.RequirePredictionPlayer(player);
        player.AddToMaxPotionCount(amount);
    }
}
