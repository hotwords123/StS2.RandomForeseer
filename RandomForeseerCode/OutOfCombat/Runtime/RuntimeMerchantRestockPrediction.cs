using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.OutOfCombat.Mirrors;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeMerchantRestockPrediction
{
    public static bool TryPredict(
        MerchantEntry entry,
        MerchantInventory inventory,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        tips = null;
        if (entry is not MerchantPotionEntry potionEntry)
        {
            return false;
        }

        return RunPrediction.TryWithRuntime<IReadOnlyList<IHoverTip>>(
            entry.Player.RunState,
            "merchant_restock_prediction",
            "predict_potion_with_runtime",
            context =>
            {
                context.CopyMerchantInventory(inventory);
                return PredictPotion(context, potionEntry);
            },
            out tips);
    }

    private static IReadOnlyList<IHoverTip> PredictPotion(RunContext context, MerchantPotionEntry source)
    {
        var entry = context.GetClone(source);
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

        var cost = (int)HookMirrors.ModifyMerchantPrice(context.RunState, entry.Player, entry, entry._cost);
        return MerchantRestockPreview.CreatePotionTips(potion, cost);
    }
}
