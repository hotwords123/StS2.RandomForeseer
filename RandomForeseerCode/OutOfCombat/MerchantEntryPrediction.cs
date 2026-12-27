using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.OutOfCombat.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class MerchantEntryPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(MerchantEntry entry)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !entry.IsStocked)
        {
            return [];
        }

        var itemTips = GetItemTips(entry);
        if (!settings.MerchantRestockPredictionEnabled ||
            !MerchantPredictionUtils.TryGetCurrentInventory(entry, out var inventory) ||
            !entry.EnoughGold ||
            !HookMirrors.ShouldRefillMerchantEntry(entry.Player.RunState, entry, entry.Player))
        {
            return itemTips;
        }

        return [.. itemTips, .. PredictRestock(entry, inventory)];
    }

    private static IReadOnlyList<IHoverTip> GetItemTips(MerchantEntry entry) => entry switch
    {
        MerchantRelicEntry { Model: { } relic } => RelicPickupPrediction.GetHoverTips(entry.Player, relic),
        MerchantPotionEntry { Model: { } potion } => PotionPrediction.GetHoverTips(entry.Player, potion),
        _ => []
    };

    private static IReadOnlyList<IHoverTip> PredictRestock(MerchantEntry entry, MerchantInventory inventory)
    {
        return Runtime.RuntimeMerchantEntryPrediction.TryPredict(entry, inventory, out var tips)
            ? tips
            : MerchantRestockPrediction.Predict(entry, inventory);
    }
}
