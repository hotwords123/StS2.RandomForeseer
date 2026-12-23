using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.OutOfCombat.Events;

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

        var tips = hoverTips.ToList();
        var predictions = ControlHoverTipPredictionRegistry.GetHoverTips(owner);
        if (owner is NEventOptionButton button)
        {
            TinkerTimePrediction.RemoveRedundantBaseCardTip(button.Option, tips, predictions);
        }

        tips.AddRange(predictions);
        var presentation = new PredictionHoverTipPresentation(tips, ModData.Settings);
        if (presentation.Count > 1)
        {
            NPredictionHoverTipPager.Attach(__instance, presentation);
        }

        hoverTips = presentation.Current;
    }
}
