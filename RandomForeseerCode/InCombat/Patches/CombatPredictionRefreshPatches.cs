using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.InCombat.Controllers;

namespace RandomForeseer.InCombat.Patches;

[HarmonyPatch(typeof(NCombatRoom))]
internal static class CombatPredictionRefreshRoomPatches
{
    [HarmonyPatch("_EnterTree")]
    [HarmonyPostfix]
    private static void Subscribe()
    {
        CombatPredictionRefreshController.Subscribe();
    }

    [HarmonyPatch("_ExitTree")]
    [HarmonyPostfix]
    private static void Unsubscribe()
    {
        CombatPredictionRefreshController.Unsubscribe();
    }
}

[HarmonyPatch(typeof(NEndTurnButton))]
internal static class EndTurnPredictionButtonPatches
{
    [HarmonyPatch("OnFocus")]
    [HarmonyPostfix]
    private static void OnFocus(NEndTurnButton __instance)
    {
        CombatPredictionRefreshController.OnEndButtonFocus(__instance);
    }

    [HarmonyPatch("OnUnfocus")]
    [HarmonyPostfix]
    private static void OnUnfocus()
    {
        CombatPredictionRefreshController.OnEndButtonUnfocus();
    }
}

/// <summary>Captures the final forecast before the first player turn-end hook runs.</summary>
[HarmonyPatch(typeof(CombatManager), nameof(CombatManager.EndPlayerTurnPhaseOneInternal), typeof(CombatTurnState))]
internal static class EndTurnPredictionResolutionPatch
{
    private static void Prefix(CombatTurnState turnState) =>
        CombatPredictionRefreshController.OnEndTurnResolutionStarting(turnState);
}
