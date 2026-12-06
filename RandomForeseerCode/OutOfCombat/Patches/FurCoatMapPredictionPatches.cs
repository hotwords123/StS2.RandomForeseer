using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(NMapScreen))]
internal static class FurCoatMapScreenPatches
{
    [HarmonyPatch(nameof(NMapScreen.Open))]
    [HarmonyPostfix]
    private static void RefreshAfterOpen(NMapScreen __instance) => FurCoatMapPrediction.Refresh(__instance);

    [HarmonyPatch(nameof(NMapScreen.SetMap))]
    [HarmonyPostfix]
    private static void RefreshAfterSetMap(NMapScreen __instance) => FurCoatMapPrediction.Refresh(__instance);

    [HarmonyPatch(nameof(NMapScreen.Close))]
    [HarmonyPostfix]
    private static void ClearAfterClose() => FurCoatMapPrediction.Clear();

    [HarmonyPatch(nameof(NMapScreen._Process))]
    [HarmonyPostfix]
    private static void SyncPreviewScales() => FurCoatMapPrediction.SyncIconScales();
}

[HarmonyPatch(typeof(NEventLayout))]
internal static class FurCoatEventLayoutPatches
{
    [HarmonyPatch(nameof(NEventLayout.AddOptions))]
    [HarmonyPostfix]
    private static void RefreshAfterAddOptions(NEventLayout __instance)
    {
        if (__instance is NAncientEventLayout)
        {
            FurCoatMapPrediction.RefreshOpenMap();
        }
    }

    [HarmonyPatch(nameof(NEventLayout.ClearOptions))]
    [HarmonyPostfix]
    private static void ClearAfterClearOptions(NEventLayout __instance)
    {
        if (__instance is NAncientEventLayout)
        {
            FurCoatMapPrediction.Clear();
        }
    }
}

[HarmonyPatch(typeof(FurCoat), nameof(FurCoat.AfterObtained))]
internal static class FurCoatAfterObtainedPatch
{
    [HarmonyPostfix]
    private static void RefreshAfterMapPointsMarked() => FurCoatMapPrediction.RefreshOpenMap();
}
