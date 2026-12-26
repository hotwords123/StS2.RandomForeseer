using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace RandomForeseer.HoverTips.Patches;

/// <summary>
/// Creates prediction card stacks and decorates individual card previews.
/// </summary>
[HarmonyPatch(typeof(NHoverTipCardContainer), nameof(NHoverTipCardContainer.Add))]
internal static class PredictionCardHoverTipCreationPatches
{
    private static readonly Color DimmedCardModulate = new(0.6f, 0.6f, 0.6f);

    /// <summary>
    /// Replaces vanilla's single-card node creation for logical bundles with one custom stack root.
    /// </summary>
    /// <returns>
    /// <see langword="false"/> after a bundle stack has been added so vanilla does not also render its first card;
    /// otherwise <see langword="true"/> to preserve normal card-tip creation.
    /// </returns>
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
}
