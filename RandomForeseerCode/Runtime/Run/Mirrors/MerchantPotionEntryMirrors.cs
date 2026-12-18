using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;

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
        var potion = PotionFactory.CreateRandomPotionOutOfCombat(player, player.PlayerRng.Shops, []).ToMutable();

        // ToMutable can retain cached canonical variables. Formatting the tip writes energy icon prefixes.
        potion._dynamicVars = potion._dynamicVars?.Clone(potion);

        // FillSlot and both constructors also mark the potion as seen in the real save.
        entry.Model = potion;
        entry.CalcCost();
        return potion;
    }
}
