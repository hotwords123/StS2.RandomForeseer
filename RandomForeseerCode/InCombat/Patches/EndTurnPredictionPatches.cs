using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace RandomForeseer.InCombat.Patches;

[HarmonyPatch(typeof(PoisonPower), nameof(PoisonPower.CalculateTotalDamageNextTurn))]
internal static class EndTurnPoisonForecastPatch
{
    private static bool Prefix(PoisonPower __instance, ref int __result)
    {
        if (DamagePredictionHealthBarForecast.GetPoisonDamage(__instance.Owner) is not { } damage)
        {
            return true;
        }

        __result = damage;
        return false;
    }
}

[HarmonyPatch(typeof(NCombatRoom))]
internal static class EndTurnPredictionCombatRoomPatches
{
    [HarmonyPatch("_EnterTree")]
    [HarmonyPostfix]
    private static void Subscribe()
    {
        EndTurnPredictionController.Subscribe();
    }

    [HarmonyPatch("_ExitTree")]
    [HarmonyPostfix]
    private static void Unsubscribe()
    {
        EndTurnPredictionController.Unsubscribe();
    }
}

[HarmonyPatch(typeof(NEndTurnButton))]
internal static class EndTurnPredictionButtonPatches
{
    [HarmonyPatch("OnFocus")]
    [HarmonyPostfix]
    private static void OnFocus(NEndTurnButton __instance)
    {
        EndTurnPredictionController.OnEndTurnButtonFocused(__instance);
    }

    [HarmonyPatch("OnUnfocus")]
    [HarmonyPostfix]
    private static void OnUnfocus()
    {
        EndTurnPredictionController.OnEndTurnButtonUnfocused();
    }
}

[HarmonyPatch]
internal static class EndTurnPredictionCreatureHoverTipsPatch
{
    // Creature focus and the state display request the creature's own tips. The shared ShowHoverTips
    // method also displays power tips and prediction damage indicator tips.
    private static IEnumerable<MethodBase> TargetMethods() =>
    [
        AccessTools.Method(typeof(NCreature), "OnFocus"),
        AccessTools.Method(typeof(NCreature), "ShowCreatureHoverTips"),
        AccessTools.Method(typeof(NCreatureStateDisplay), "OnHovered")
    ];

    private static void Prefix(object __instance, out NCreature? __state)
    {
        __state = EndTurnPredictionCreatureHoverTips.HoverSource;
        EndTurnPredictionCreatureHoverTips.HoverSource = __instance switch
        {
            NCreature creature => creature,
            NCreatureStateDisplay display => NCombatRoom.Instance?.GetCreatureNode(display._creature),
            _ => null
        };
    }

    private static void Finalizer(NCreature? __state)
    {
        EndTurnPredictionCreatureHoverTips.HoverSource = __state;
    }
}
