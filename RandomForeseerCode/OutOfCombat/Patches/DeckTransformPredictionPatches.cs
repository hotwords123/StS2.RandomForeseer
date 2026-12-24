using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(NDeckTransformSelectScreen))]
internal static class DeckTransformSelectionScreenPatches
{
    [HarmonyPatch(nameof(NDeckTransformSelectScreen.ShowScreen))]
    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    private static void InitializePredictor(
        IReadOnlyList<CardModel> cards,
        ref Func<CardModel, CardTransformation> cardToTransformation,
        CardSelectorPrefs prefs)
    {
        if (cardToTransformation.Target is not DeckTransformPrediction prediction)
        {
            return;
        }

        var predictor = prediction.CreatePredictor(cards, prefs.MaxSelect);
        cardToTransformation = predictor.GetTransformation;
    }

    [HarmonyPatch("OnCardClicked")]
    [HarmonyPostfix]
    private static void RefreshHoverTips(NDeckTransformSelectScreen __instance, CardModel card)
    {
        var holder = __instance._grid.GetCardHolder(card);
        if (holder is not { _isHovered: true })
        {
            return;
        }

        NHoverTipSet.Remove(holder);
        if (!__instance._previewContainer.Visible)
        {
            holder.Call(NCardHolder.MethodName.CreateHoverTips);
        }
    }

    [HarmonyPatch(nameof(NDeckTransformSelectScreen.OpenPreviewScreen))]
    [HarmonyPrefix]
    private static void PreparePreview(NDeckTransformSelectScreen __instance)
    {
        // Patches from other mods may enumerate the preview before vanilla. Freeze results before either reads it.
        if (__instance._cardToTransformation.Target is IDeckTransformPreviewPredictor predictor)
        {
            predictor.PreparePreview(__instance._selectedCards);
        }
    }
}

[HarmonyPatch(
    typeof(CardSelectCmd),
    nameof(CardSelectCmd.FromDeckForTransformation),
    typeof(Player),
    typeof(CardSelectorPrefs),
    typeof(Func<CardModel, CardTransformation>))]
internal static class DeckTransformPredictionInjectionPatch
{
    // Work around Harmony 2.4.2/2.4.3 writing stale __args values over earlier ref changes.
    // Run after observers such as Skada until the game's bundled Harmony synchronizes these values.
    [HarmonyPrefix]
    [HarmonyPriority(Priority.Last)]
    private static void InjectPredictor(ref Func<CardModel, CardTransformation>? cardToTransformation)
    {
        // Patch this boundary before vanilla replaces null with its default transformation factory.
        // Explicit factories may implement different transform rules and must remain untouched.
        var source = PredictionSourceContext.CurrentSource;
        if (cardToTransformation is not null || source is null)
        {
            return;
        }

        try
        {
            if (DeckTransformPrediction.TryResolve(source, out var prediction))
            {
                cardToTransformation = prediction.DefaultTransformation;
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"Failed to inject deck transform preview predictor: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "deck_transform_prediction",
                "inject_preview_predictor",
                CreateTelemetryContext(source));
        }
    }

    private static object? CreateTelemetryContext(PredictionSource source)
    {
        return source switch
        {
            PredictionSource.Relic relicSource => new
            {
                Relic = TelemetryContext.ForModel(relicSource.Model)
            },
            PredictionSource.Event eventSource => new
            {
                Event = TelemetryContext.ForModel(eventSource.Model),
                Option = eventSource.Option.TextKey
            },
            PredictionSource.BlitzMerchant merchantSource => new
            {
                MerchantEntry = merchantSource.Entry.MerchantEntryType.ToString()
            },
            _ => null
        };
    }
}
