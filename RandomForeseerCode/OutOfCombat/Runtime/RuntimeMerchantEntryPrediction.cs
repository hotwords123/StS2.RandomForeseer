using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.OutOfCombat.Mirrors;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeMerchantEntryPrediction
{
    public static bool TryPredict(
        MerchantEntry entry,
        MerchantInventory inventory,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        if (entry is not MerchantCardEntry and not MerchantRelicEntry and not MerchantPotionEntry)
        {
            tips = null;
            return false;
        }

        return RunPrediction.TryWithRuntime(
            entry.Player.RunState,
            "merchant_restock_prediction",
            "predict_with_runtime",
            context =>
            {
                var stock = context.CopyMerchantInventory(inventory);
                return context.GetClone(entry) switch
                {
                    MerchantCardEntry card => PredictCard(context, card, stock),
                    MerchantRelicEntry relic => PredictRelic(context, relic, stock),
                    MerchantPotionEntry potion => PredictPotion(context, potion),
                    _ => throw context.Unsupported("Unsupported merchant entry.")
                };
            },
            out tips);
    }

    private static IReadOnlyList<IHoverTip> PredictCard(
        RunContext context,
        MerchantCardEntry entry,
        MerchantInventory inventory)
    {
        // Vanilla deck entry effects and payment do not affect the replacement or its price.
        var card = MerchantCardEntryMirrors.RestockAfterPurchase(context, entry, inventory);
        return MerchantRestockPreview.CreateCardTips(card, GetCost(entry));
    }

    private static IReadOnlyList<IHoverTip> PredictRelic(
        RunContext context,
        MerchantRelicEntry entry,
        MerchantInventory inventory)
    {
        var player = entry.Player;
        var obtained = entry.Model!;

        // Apply pickup effects before restocking, even when pickup tips are hidden.
        RelicCmdMirrors.Obtain(context, obtained, player);

        var restocked = MerchantRelicEntryMirrors.RestockAfterPurchase(context, entry, inventory);
        var restockTips = MerchantRestockPreview.CreateRelicTips(restocked, GetCost(entry));
        if (!RelicPickupPrediction.IsPredictionEnabled(obtained))
        {
            return restockTips;
        }

        var visible = context.RunHistory.GetVisibleHistory(ModData.Settings.FairModeEnabled);
        return [.. RunPredictionProjector.Project(visible, rootRelic: obtained), .. restockTips];
    }

    private static IReadOnlyList<IHoverTip> PredictPotion(RunContext context, MerchantPotionEntry entry)
    {
        if (!MerchantRestockPreview.CanProcurePotion(entry))
        {
            return [];
        }

        var potion = MerchantPotionEntryMirrors.RestockAfterPurchase(context, entry);
        if (potion == null)
        {
            // A provider veto completes the prediction without retrying the decision.
            return [];
        }

        return MerchantRestockPreview.CreatePotionTips(potion, GetCost(entry));
    }

    private static int GetCost(MerchantEntry entry) =>
        (int)HookMirrors.ModifyMerchantPrice(entry.Player.RunState, entry.Player, entry, entry._cost);
}
