using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Saves;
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

        var presentation = new PredictionHoverTipPresentation(
            [.. hoverTips, .. ControlHoverTipPredictionRegistry.GetHoverTips(owner)],
            ModData.Settings);

        // Match NHoverTipSet.Init's IHoverTip lookup so a custom card tip can opt out of discovery.
        foreach (var tip in presentation.RemovedVanillaTips)
        {
            if (tip is CardHoverTip && tip.CanonicalModel is CardModel card)
            {
                SaveManager.Instance.MarkCardAsSeen(card);
            }
        }

        if (presentation.Count > 1)
        {
            NPredictionHoverTipPager.Attach(__instance, presentation);
        }

        hoverTips = presentation.Current;
    }
}
