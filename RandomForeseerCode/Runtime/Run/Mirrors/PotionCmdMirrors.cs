using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class PotionCmdMirrors
{
    /// <summary>Mirrors <see cref="PotionCmd.TryToProcure(PotionModel, Player, int)"/>.</summary>
    /// <remarks>Supply an unclaimed mutable potion from this prediction.</remarks>
    public static PotionProcureResult TryToProcure(
        RunContext context,
        PotionModel potion,
        Player player,
        int slotIndex = -1)
    {
        context.RequirePredictionPlayer(player);
        potion.AssertMutable();

        var result = new PotionProcureResult { potion = potion };
        if (!context.IterateHookListeners().All(listener => listener.ShouldProcurePotion(potion, player)))
        {
            result.failureReason = PotionProcureFailureReason.NotAllowed;
            return result;
        }

        // RitsuLib registers potions added through Player.AddPotionInternal even in silent mode.
        var slots = player._potionSlots;
        if (slotIndex < 0)
        {
            slotIndex = slots.IndexOf(null);
        }

        if (slotIndex < 0 || slots[slotIndex] != null)
        {
            result.failureReason = PotionProcureFailureReason.TooFull;
            return result;
        }

        potion.Owner = player;
        slots[slotIndex] = potion;
        result.success = true;
        context.Record(new PotionProcured(potion));

        // Skip AfterPotionProcured. Outside combat it only refreshes BeltBuckle's display.
        return result;
    }
}
