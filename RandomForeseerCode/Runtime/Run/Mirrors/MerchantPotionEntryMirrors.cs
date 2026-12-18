using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="MerchantPotionEntry"/>.</summary>
internal static class MerchantPotionEntryMirrors
{
    /// <summary>Mirrors <see cref="MerchantPotionEntry.RestockAfterPurchase"/>.</summary>
    /// <param name="entry">The inventory slot in the prediction graph.</param>
    public static PotionModel RestockAfterPurchase(MerchantPotionEntry entry)
    {
        // Restock computes a blacklist but passes an empty one to FillSlot. Duplicates are possible.
        var player = entry.Player;
        var shops = player.PlayerRng.Shops;
        var potion = PotionFactoryMirrors.CreateRandomPotionOutOfCombat(player, shops, []).ToMutable();

        // ToMutable can retain cached canonical variables. Formatting the tip writes energy icon prefixes.
        potion._dynamicVars = potion._dynamicVars?.Clone(potion);

        // FillSlot and both constructors also mark the potion as seen in the real save.
        entry.Model = potion;
        entry._cost = CalcCost(potion, shops);
        return potion;
    }

    /// <summary>Mirrors <see cref="MerchantPotionEntry.CalcCost"/> before merchant price modifiers.</summary>
    private static int CalcCost(PotionModel potion, Rng shops)
    {
        var cost = MerchantPotionEntry.GetCost(potion.Rarity);
        return (int)Mathf.Round(cost * shops.NextFloat(0.95f, 1.05f));
    }
}
