using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="MerchantRelicEntry"/>.</summary>
internal static class MerchantRelicEntryMirrors
{
    /// <summary>Mirrors <see cref="MerchantRelicEntry.RestockAfterPurchase"/>.</summary>
    public static RelicModel RestockAfterPurchase(
        RunContext context,
        MerchantRelicEntry entry,
        MerchantInventory inventory)
    {
        // The purchased relic stays in its slot until the replacement has been drawn.
        var blacklist = inventory.RelicEntries
            .Select(other => other.Model?.CanonicalInstance)
            .OfType<RelicModel>()
            .ToHashSet();

        var player = entry.Player;
        var rarity = RelicFactory.RollRarity(player.PlayerRng.Shops);
        var relic = RelicFactoryMirrors.PullNextRelicFromBack(
            context,
            player,
            rarity,
            relic => !blacklist.Contains(relic) && relic.IsAllowedInShops);

        // SetModel also marks the relic as seen in the live save.
        entry.Model = relic.ToMutable();
        entry._cost = CalcCost(entry);
        return entry.Model;
    }

    /// <summary>Mirrors <see cref="MerchantRelicEntry.CalcCost"/> before merchant price modifiers.</summary>
    private static int CalcCost(MerchantRelicEntry entry) =>
        (int)Math.Round(entry.Model!.MerchantCost * entry.Player.PlayerRng.Shops.NextFloat(0.85f, 1.15f));
}
