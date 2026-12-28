using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="MerchantCardEntry"/>.</summary>
internal static class MerchantCardEntryMirrors
{
    /// <summary>Mirrors <see cref="MerchantCardEntry.RestockAfterPurchase"/>.</summary>
    public static CardModel RestockAfterPurchase(
        RunContext context,
        MerchantCardEntry entry,
        MerchantInventory inventory)
    {
        entry.IsOnSale = false;
        Populate(context, entry, inventory);
        return entry.CreationResult!.Card;
    }

    /// <summary>Mirrors <see cref="MerchantCardEntry.Populate"/>.</summary>
    private static void Populate(RunContext context, MerchantCardEntry entry, MerchantInventory inventory)
    {
        // The purchased card still occupies its slot when vanilla builds the blacklist.
        var blacklist = inventory.CardEntries
            .Select(other => other.CreationResult?.Card.CanonicalInstance)
            .OfType<CardModel>()
            .ToHashSet();

        var player = entry.Player;
        var pool = entry._cardPool;
        entry.CreationResult = entry switch
        {
            { _cardType: { } type } =>
                CardFactoryMirrors.CreateForMerchant(context, player, pool, blacklist, type),
            { _cardRarity: { } rarity } =>
                CardFactoryMirrors.CreateForMerchant(context, player, pool, blacklist, rarity),
            _ => throw new InvalidOperationException("MerchantCardEntry has neither card type nor rarity")
        };

        // The post-purchase inventory refresh repeats this hook. Vanilla eggs and Fresnel Lens
        // have no further effect on an already modified card in the ordinary shop.
        MerchantHookMirrors.ModifyMerchantCardCreationResults(context, player, [entry.CreationResult]);
        entry._cost = CalcCost(entry);
    }

    /// <summary>Mirrors <see cref="MerchantCardEntry.CalcCost"/> for a restock after the sale ends.</summary>
    private static int CalcCost(MerchantCardEntry entry)
    {
        var cost = MerchantCardEntry.GetCost(entry.CreationResult!.Card);
        return Mathf.RoundToInt(cost * entry.Player.PlayerRng.Shops.NextFloat(0.95f, 1.05f));
    }
}
