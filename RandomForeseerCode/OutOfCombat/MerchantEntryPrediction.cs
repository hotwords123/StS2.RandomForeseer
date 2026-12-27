using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.OutOfCombat.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class MerchantEntryPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(MerchantEntry entry, bool includeRestock = true)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !entry.IsStocked)
        {
            return [];
        }

        // EnoughGold uses the current offer's price after discounts, including a teammate's own relics.
        if (!entry.EnoughGold)
        {
            return settings.Allows(PredictionFairness.UnfairInAllModes) ? GetItemTips(entry) : [];
        }

        if (!includeRestock || !settings.MerchantRestockPredictionEnabled ||
            !MerchantPredictionUtils.TryGetCurrentInventory(entry, out var inventory) ||
            !HookMirrors.ShouldRefillMerchantEntry(entry.Player.RunState, entry, entry.Player))
        {
            return GetItemTips(entry);
        }

        // Buying a potion does not use it. Relic pickup effects are part of the restock simulation.
        return entry is MerchantPotionEntry
            ? [.. GetItemTips(entry), .. PredictRestock(entry, inventory)]
            : PredictRestock(entry, inventory);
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
