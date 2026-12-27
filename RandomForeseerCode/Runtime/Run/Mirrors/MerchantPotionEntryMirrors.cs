using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="MerchantPotionEntry"/>.</summary>
internal static class MerchantPotionEntryMirrors
{
    /// <summary>Mirrors <see cref="MerchantPotionEntry.RestockAfterPurchase"/>.</summary>
    /// <returns>The new potion in the copied slot, or null if the offer was omitted.</returns>
    public static PotionModel? RestockAfterPurchase(RunContext context, MerchantPotionEntry entry)
    {
        var offer = CreateRestockOffer(entry, entry.Player.PlayerRng.Shops, context.RunDecisionProviders);
        if (offer is not var (canonical, price))
        {
            return null;
        }

        // ToMutable can retain cached canonical variables. Formatting the tip writes energy icon prefixes.
        var potion = canonical.ToMutable();
        potion._dynamicVars = potion._dynamicVars?.Clone(potion);

        // FillSlot and both constructors also mark the potion as seen in the real save.
        entry.Model = potion;
        entry._cost = price;
        return potion;
    }

    /// <summary>Mirrors the draw and pricing in <see cref="MerchantPotionEntry.FillSlot"/>.</summary>
    /// <returns>The canonical potion and price before modifiers, or null to omit the offer.</returns>
    public static PotionRestockResult? CreateRestockOffer(
        MerchantPotionEntry entry,
        Rng shops,
        DecisionProviders<RunDecisionProvider>? providers)
    {
        // Restock computes a blacklist but passes an empty one to FillSlot. Existing stock can reappear.
        var candidates = PotionFactoryMirrors.GetOutOfCombatOptions(entry.Player, []);
        if (providers != null)
        {
            var decision = providers.Invoke(
                new PotionRestockContext(entry, candidates),
                static (provider, context) => provider.RestockPotion(context));

            switch (decision.Kind)
            {
                case DecisionKind.Handled:
                    return decision.Value;

                case DecisionKind.Unsupported:
                    return null;
            }
        }

        var potion = PotionFactoryMirrors.DrawByRarity(candidates, shops);
        return new(potion, CalcCost(potion, shops));
    }

    /// <summary>Mirrors <see cref="MerchantPotionEntry.CalcCost"/> before merchant price modifiers.</summary>
    private static int CalcCost(PotionModel potion, Rng shops)
    {
        var cost = MerchantPotionEntry.GetCost(potion.Rarity);
        return (int)Mathf.Round(cost * shops.NextFloat(0.95f, 1.05f));
    }
}
