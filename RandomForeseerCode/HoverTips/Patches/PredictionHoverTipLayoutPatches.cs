using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;

namespace RandomForeseer.HoverTips.Patches;

[HarmonyPatch(typeof(NHoverTipCardContainer), nameof(NHoverTipCardContainer.LayoutResizeAndReposition))]
internal static class PredictionHoverTipCardContainerLayoutPatch
{
    [HarmonyPrefix]
    private static bool Prefix(
        NHoverTipCardContainer __instance,
        Vector2 globalStartLocation,
        HoverTipAlignment alignment)
    {
        return !PredictionHoverTipLayout.TryLayoutPredictionCardTips(__instance, globalStartLocation, alignment);
    }
}

/// <summary>
/// Captures precise HoverTip source geometry and applies fallback placement after vanilla alignment.
/// </summary>
[HarmonyPatch(typeof(NHoverTipSet))]
internal static class PredictionHoverTipSetAlignmentPatches
{
    /// <summary>
    /// Keeps the prediction layout intact when vanilla would correct the card and text positions each frame.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet._Process))]
    [HarmonyPrefix]
    private static bool FollowOwnerWithPredictionLayout(NHoverTipSet __instance)
    {
        return !PredictionHoverTipLayout.TryFollowOwner(__instance);
    }

    /// <summary>
    /// Records the hovered card's exact hitbox before vanilla reduces it to a side anchor for alignment.
    /// </summary>
    /// <remarks>
    /// Card-holder text uses an additional gap, so that spacing is recorded with the source geometry for fallback.
    /// </remarks>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForCardHolder))]
    [HarmonyPrefix]
    private static void RecordCardHolderSourceRect(NHoverTipSet __instance, NCardHolder holder)
    {
        NPredictionHoverTipPager.Find(__instance)?.RememberAlignment(
            holder,
            static (tipSet, target) => tipSet.SetAlignmentForCardHolder(target));

        var container = __instance._cardHoverTipContainer;
        if (ShouldRecordSourceRect(container))
        {
            // LayoutResizeAndReposition only receives a side anchor. Record the hovered card rect so fallback
            // placement can center above the card instead of guessing from the left/right edge.
            PredictionHoverTipLayout.RecordContext(
                __instance,
                holder.Hitbox.GetGlobalRect(),
                HoverTip.GetHoverTipAlignment(holder),
                PredictionHoverTipLayout.CardHolderTextGap);
        }
    }

    /// <summary>
    /// Checks visibility and hitbox overlap after vanilla card-holder alignment.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForCardHolder))]
    [HarmonyPostfix]
    private static void ApplyCardHolderFallbackLayout(NHoverTipSet __instance)
    {
        PredictionHoverTipLayout.ApplyFallbackIfNeeded(__instance);
    }

    /// <summary>
    /// Records the hovered relic icon bounds before vanilla aligns its complete HoverTip set.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForRelic))]
    [HarmonyPrefix]
    private static void RecordRelicSourceRect(NHoverTipSet __instance, NRelic relic)
    {
        NPredictionHoverTipPager.Find(__instance)?.RememberAlignment(
            relic,
            static (tipSet, target) => tipSet.SetAlignmentForRelic(target));

        var container = __instance._cardHoverTipContainer;
        if (ShouldRecordSourceRect(container))
        {
            PredictionHoverTipLayout.RecordContext(
                __instance,
                relic.Icon.GetGlobalRect(),
                HoverTip.GetHoverTipAlignment(relic));
        }
    }

    /// <summary>
    /// Checks visibility and icon overlap after vanilla relic alignment.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForRelic))]
    [HarmonyPostfix]
    private static void ApplyRelicFallbackLayout(NHoverTipSet __instance)
    {
        PredictionHoverTipLayout.ApplyFallbackIfNeeded(__instance);
    }

    /// <summary>
    /// Records the source bounds before vanilla lays out text and cards below its requested anchor.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentBelow))]
    [HarmonyPrefix]
    private static void RecordBelowSourceRect(NHoverTipSet __instance, Vector2 globalPosition)
    {
        NPredictionHoverTipPager.Find(__instance)?.RememberAlignmentBelow(globalPosition);

        var container = __instance._cardHoverTipContainer;
        if (ShouldRecordSourceRect(container))
        {
            // Right inside SetAlignmentBelow controls card growth, not text placement relative to the source.
            PredictionHoverTipLayout.RecordContext(__instance, __instance._owner.GetGlobalRect());
        }
    }

    /// <summary>
    /// Checks visibility and source overlap after vanilla below-source alignment.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentBelow))]
    [HarmonyPostfix]
    private static void ApplyBelowFallbackLayout(NHoverTipSet __instance)
    {
        PredictionHoverTipLayout.ApplyFallbackIfNeeded(__instance);
    }

    /// <summary>
    /// Records the requested global bounds, including merchant hitboxes at their final hover-tween scale.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignment), typeof(Rect2), typeof(HoverTipAlignment))]
    [HarmonyPrefix]
    private static void RecordRectSourceRect(
        NHoverTipSet __instance,
        Rect2 globalRect,
        HoverTipAlignment alignment)
    {
        NPredictionHoverTipPager.Find(__instance)?.RememberAlignment(globalRect, alignment);

        var container = __instance._cardHoverTipContainer;
        if (ShouldRecordSourceRect(container))
        {
            PredictionHoverTipLayout.RecordContext(__instance, globalRect, alignment);
        }
    }

    /// <summary>
    /// Checks visibility and source overlap after vanilla rectangle alignment.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignment), typeof(Rect2), typeof(HoverTipAlignment))]
    [HarmonyPostfix]
    private static void ApplyRectFallbackLayout(NHoverTipSet __instance)
    {
        PredictionHoverTipLayout.ApplyFallbackIfNeeded(__instance);
    }

    /// <summary>
    /// Limits source tracking to initialized containers that actually need prediction fallback behavior.
    /// </summary>
    private static bool ShouldRecordSourceRect(NHoverTipCardContainer? container)
    {
        return container?.GetChildren().OfType<Control>().Any(PredictionHoverTipMeta.IsPredictionCard) is true;
    }
}
