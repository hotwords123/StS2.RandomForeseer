using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.InCombat.UI;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat.Patches;

[HarmonyPatch(typeof(NCombatRoom), nameof(NCombatRoom.RemoveCreatureNode))]
internal static class CombatPredictionOverlayRemoveOnCreatureRemovedPatch
{
    private static void Postfix(NCreature node)
    {
        try
        {
            CombatPredictionOverlay.Remove(node.Entity);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Combat prediction indicator cleanup failed on creature removed: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_prediction_overlay",
                "remove_on_creature_removed");
        }
    }
}
