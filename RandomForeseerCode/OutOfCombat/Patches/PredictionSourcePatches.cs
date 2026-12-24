using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(RelicCmd), nameof(RelicCmd.Obtain), typeof(RelicModel), typeof(Player), typeof(int))]
internal static class RelicPredictionSourcePatch
{
    [HarmonyPrefix]
    private static void EnterSource(RelicModel relic, out IDisposable? __state)
    {
        __state = PredictionSourceContext.EnterRelic(relic);
    }

    [HarmonyFinalizer]
    private static void RestoreCallerSource(IDisposable? __state)
    {
        // The async original captured this source in its ExecutionContext before returning its Task.
        // Restore the caller immediately so unrelated work started before Task completion cannot inherit it.
        __state?.Dispose();
    }
}

[HarmonyPatch(typeof(EventOption), nameof(EventOption.Chosen))]
internal static class EventOptionPredictionSourcePatch
{
    [HarmonyPrefix]
    private static void EnterSource(EventOption __instance, out IDisposable? __state)
    {
        __state = PredictionSourceContext.EnterEventOption(__instance);
    }

    [HarmonyFinalizer]
    private static void RestoreCallerSource(IDisposable? __state)
    {
        // EventOption.Chosen captures the source for its continuations before returning its Task.
        __state?.Dispose();
    }
}

[HarmonyPatch(typeof(BlitzMerchantCardTransformEntry), "OnTrySelect")]
internal static class BlitzMerchantPredictionSourcePatch
{
    [HarmonyPrefix]
    private static void EnterSource(BlitzMerchantCardTransformEntry __instance, out IDisposable __state)
    {
        __state = PredictionSourceContext.EnterBlitzMerchant(__instance);
    }

    [HarmonyFinalizer]
    private static void RestoreCallerSource(IDisposable? __state)
    {
        __state?.Dispose();
    }
}
