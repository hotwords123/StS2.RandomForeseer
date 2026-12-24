using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.Data;

namespace RandomForeseer.HoverTips.Patches;

[HarmonyPatch(typeof(NHoverTipSet), nameof(NHoverTipSet.Init))]
internal static class PredictionHoverTipPreparationPatch
{
    [HarmonyPriority(Priority.First)]
    private static void Prefix(NHoverTipSet __instance, Control owner, ref IEnumerable<IHoverTip> hoverTips)
    {
        // The pager reuses Init to populate a new pair of containers with an already prepared page.
        if (NPredictionHoverTipPager.Find(__instance) != null)
        {
            return;
        }

        var presentation = new PredictionHoverTipPresentation([
            .. hoverTips,
            .. ControlHoverTipPredictionRegistry.GetHoverTips(owner)
        ], ModData.Settings);
        if (presentation.Count > 1)
        {
            NPredictionHoverTipPager.Attach(__instance, presentation);
        }

        hoverTips = presentation.Current;
    }
}
