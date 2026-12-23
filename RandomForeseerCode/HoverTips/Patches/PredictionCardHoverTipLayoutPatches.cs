using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;

namespace RandomForeseer.HoverTips.Patches;

/// <summary>
/// Bridges vanilla card-container creation and layout to prediction-aware controls.
/// </summary>
[HarmonyPatch(typeof(NHoverTipCardContainer))]
internal static class PredictionCardHoverTipContainerPatches
{
    private static readonly Color DimmedCardModulate = new(0.6f, 0.6f, 0.6f);

    /// <summary>
    /// Replaces vanilla's single-card node creation for logical bundles with one custom stack root.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> after a bundle stack has been added so vanilla does not also render its first card;
    /// otherwise <see langword="true"/> to preserve normal card-tip creation.
    /// </returns>
    [HarmonyPatch(nameof(NHoverTipCardContainer.Add))]
    [HarmonyPrefix]
    private static bool AddPredictionCardBundleTip(NHoverTipCardContainer __instance, CardHoverTip cardTip)
    {
        if (cardTip is not PredictionCardBundleHoverTip bundleTip)
        {
            return true;
        }

        var control = PredictionHoverTipControlFactory.CreateAndAddStack(__instance, bundleTip);
        if (bundleTip.IsDimmed)
        {
            control.Modulate = DimmedCardModulate;
        }

        PredictionHoverTipMeta.MarkPredictionCard(control);
        return false;
    }

    /// <summary>
    /// Captures the existing children before vanilla adds an individual prediction card.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipCardContainer.Add))]
    [HarmonyPrefix]
    [HarmonyPriority(Priority.First)]
    private static void CaptureExistingTipRoots(
        NHoverTipCardContainer __instance,
        CardHoverTip cardTip,
        out HashSet<ulong>? __state)
    {
        __state = cardTip is PredictionCardHoverTip
            ? __instance.GetChildren().Select(child => child.GetInstanceId()).ToHashSet()
            : null;
    }

    /// <summary>
    /// Marks the new preview root and decorates the card after other patches can wrap or replace its nodes.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipCardContainer.Add))]
    [HarmonyPostfix]
    [HarmonyPriority(Priority.Last)]
    private static void MarkPredictionCardTip(
        NHoverTipCardContainer __instance,
        CardHoverTip cardTip,
        HashSet<ulong>? __state)
    {
        if (cardTip is not PredictionCardHoverTip predictionTip || __state is null)
        {
            return;
        }

        foreach (var root in __instance.GetChildren().OfType<Control>())
        {
            if (__state.Contains(root.GetInstanceId()) ||
                FindPreviewCard(root, predictionTip.Card) is not { } card)
            {
                continue;
            }

            PredictionHoverTipMeta.MarkPredictionCard(root);
            PredictionHoverTipControlFactory.AddSourceIcon(card, predictionTip.Source);
            if (predictionTip.IsDimmed)
            {
                card.Modulate = DimmedCardModulate;
            }

            return;
        }
    }

    private static NCard? FindPreviewCard(Node node, CardModel model)
    {
        if (node is NCard card)
        {
            return card.Model == model ? card : null;
        }

        foreach (var child in node.GetChildren())
        {
            if (FindPreviewCard(child, model) is { } preview)
            {
                return preview;
            }
        }

        return null;
    }

    /// <summary>
    /// Gives prediction layout the first opportunity to size and position the card container.
    /// </summary>
    /// <remarks>
    /// <see cref="PredictionCardHoverTipLayout.TryLayoutPredictionCardTips"/> returns whether it handled the layout,
    /// while a Harmony prefix returns whether the original should run, so the result must be inverted.
    /// </remarks>
    [HarmonyPatch(nameof(NHoverTipCardContainer.LayoutResizeAndReposition))]
    [HarmonyPrefix]
    private static bool LayoutPredictionCardTips(
        NHoverTipCardContainer __instance,
        Vector2 globalStartLocation,
        HoverTipAlignment alignment)
    {
        var handled = PredictionCardHoverTipLayout.TryLayoutPredictionCardTips(
            __instance,
            globalStartLocation,
            alignment);
        return !handled;
    }
}

/// <summary>
/// Captures precise HoverTip source geometry and applies fallback placement after vanilla alignment.
/// </summary>
[HarmonyPatch(typeof(NHoverTipSet))]
internal static class PredictionCardHoverTipSetAlignmentPatches
{
    /// <summary>
    /// Keeps the prediction layout intact when vanilla would correct the card and text positions each frame.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet._Process))]
    [HarmonyPrefix]
    private static bool FollowOwnerWithPredictionLayout(NHoverTipSet __instance)
    {
        return !PredictionCardHoverTipLayout.TryFollowOwner(__instance);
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
            PredictionCardHoverTipLayoutState.RecordContext(
                container,
                holder.Hitbox.GetGlobalRect(),
                HoverTip.GetHoverTipAlignment(holder),
                PredictionCardHoverTipLayout.CardHolderTextGap);
        }
    }

    /// <summary>
    /// Checks whether vanilla card-holder alignment still requires prediction top/bottom fallback.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForCardHolder))]
    [HarmonyPostfix]
    private static void ApplyCardHolderFallbackLayout(NHoverTipSet __instance)
    {
        PredictionCardHoverTipLayout.ApplyFallbackLayoutIfStillOverflowing(__instance);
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
            PredictionCardHoverTipLayoutState.RecordContext(
                container,
                relic.Icon.GetGlobalRect(),
                HoverTip.GetHoverTipAlignment(relic));
        }
    }

    /// <summary>
    /// Checks whether vanilla relic alignment still requires prediction top/bottom fallback.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentForRelic))]
    [HarmonyPostfix]
    private static void ApplyRelicFallbackLayout(NHoverTipSet __instance)
    {
        PredictionCardHoverTipLayout.ApplyFallbackLayoutIfStillOverflowing(__instance);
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
            PredictionCardHoverTipLayoutState.RecordContext(container, __instance._owner.GetGlobalRect());
        }
    }

    /// <summary>
    /// Checks below-source layout for overflow after vanilla has corrected both containers and their overlap.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignmentBelow))]
    [HarmonyPostfix]
    private static void ApplyBelowFallbackLayout(NHoverTipSet __instance)
    {
        PredictionCardHoverTipLayout.ApplyFallbackLayoutIfStillOverflowing(__instance);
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
            PredictionCardHoverTipLayoutState.RecordContext(container, globalRect, alignment);
        }
    }

    /// <summary>
    /// Checks arbitrary-rectangle alignment for prediction top/bottom fallback after vanilla overflow correction.
    /// </summary>
    [HarmonyPatch(nameof(NHoverTipSet.SetAlignment), typeof(Rect2), typeof(HoverTipAlignment))]
    [HarmonyPostfix]
    private static void ApplyRectFallbackLayout(NHoverTipSet __instance)
    {
        PredictionCardHoverTipLayout.ApplyFallbackLayoutIfStillOverflowing(__instance);
    }

    /// <summary>
    /// Limits source tracking to initialized containers that actually need prediction fallback behavior.
    /// </summary>
    private static bool ShouldRecordSourceRect(NHoverTipCardContainer? container)
    {
        return container?.GetChildren().OfType<Control>().Any(PredictionHoverTipMeta.IsPredictionCard) is true;
    }
}
