using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Api;

/// <summary>Maintains private decision state across one out-of-combat prediction.</summary>
public abstract class RunDecisionProvider
{
    /// <summary>Chooses the replacement potion and its price in a single decision.</summary>
    /// <remarks>Random Foreseer applies merchant price modifiers after accepting the result.</remarks>
    public virtual Decision<PotionRestockResult> RestockPotion(PotionRestockContext context) =>
        Decision<PotionRestockResult>.NotHandled;
}

/// <summary>Inputs to one potion restock. Borrow all objects read-only for this call.</summary>
public sealed class PotionRestockContext : IDecisionContext<PotionRestockResult>
{
    /// <summary>
    /// The slot still displaying the original offer. Reading <see cref="MerchantEntry.Cost"/> or
    /// <see cref="MerchantEntry.EnoughGold"/> can invoke price modifiers for that offer.
    /// </summary>
    public MerchantPotionEntry Entry { get; }

    /// <summary>Eligible canonical potions before the rarity roll. Existing stock may appear again.</summary>
    public IReadOnlyList<PotionModel> Candidates { get; }

    internal PotionRestockContext(MerchantPotionEntry entry, IReadOnlyList<PotionModel> candidates)
    {
        Entry = entry;
        Candidates = candidates;
    }

    bool IDecisionContext<PotionRestockResult>.IsValidResult(PotionRestockResult result) =>
        result.PriceBeforeModifiers >= 0 && Candidates.Contains(result.Potion);
}

/// <summary>A replacement offer before merchant price modifiers.</summary>
/// <param name="Potion">One of the canonical instances in <see cref="PotionRestockContext.Candidates"/>.</param>
/// <param name="PriceBeforeModifiers">The nonnegative price including any random variation.</param>
public readonly record struct PotionRestockResult(PotionModel Potion, int PriceBeforeModifiers);
