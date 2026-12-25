using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rewards;

namespace RandomForeseer.Api;

/// <summary>Maintains private decision state across one out-of-combat prediction.</summary>
public abstract class RunDecisionProvider
{
    /// <summary>Returns a provider at the current prediction point, or <see langword="null"/> if this provider cannot fork.</summary>
    /// <remarks>
    /// Leave this provider unchanged. Both paths may continue independently and fork again.
    /// Copy all mutable decision state. Stateless or immutable providers may return this instance.
    /// </remarks>
    public virtual RunDecisionProvider? Fork() => null;

    /// <summary>Chooses the potion and base price for <see cref="MerchantPotionEntry.RestockAfterPurchase"/>.</summary>
    /// <remarks>Include random price variation. Merchant price modifiers apply afterwards.</remarks>
    public virtual Decision<PotionRestockResult> RestockPotion(PotionRestockContext context) =>
        Decision<PotionRestockResult>.NotHandled;

    /// <summary>Chooses one potion for an event that samples its pool without a rarity roll.</summary>
    /// <remarks>Return a canonical instance from the supplied candidates.</remarks>
    public virtual Decision<PotionModel> PickUniformPotion(UniformPotionContext context) =>
        Decision<PotionModel>.NotHandled;

    /// <summary>Decides whether <see cref="PotionRewardOdds.Roll"/> adds a potion to combat rewards.</summary>
    /// <remarks>
    /// Forced drops bypass this roll. The result affects future drop odds.
    /// <see cref="PickPotionReward"/> determines the potion when the reward is populated.
    /// </remarks>
    public virtual Decision<bool> RollPotionReward(PotionRewardRollContext context) =>
        Decision<bool>.NotHandled;

    /// <summary>Chooses the potion for <see cref="PotionReward.Populate"/> when the reward has no fixed potion.</summary>
    /// <remarks>
    /// Each reward is a separate decision. The same potion can appear more than once on a page.
    /// Return a canonical instance from the supplied candidates.
    /// </remarks>
    public virtual Decision<PotionModel> PickPotionReward(PotionRewardContext context) =>
        Decision<PotionModel>.NotHandled;
}

/// <summary>Inputs to one potion restock. Borrow all objects read-only for this call.</summary>
public sealed class PotionRestockContext : IDecisionContext<PotionRestockResult>
{
    /// <summary>
    /// The entry still holds the original offer. The entry and its player may be prediction copies.
    /// Reading <see cref="MerchantEntry.Cost"/> or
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

/// <summary>Inputs to one uniform event draw. Borrow all objects read-only for this call.</summary>
public sealed class UniformPotionContext : IDecisionContext<PotionModel>
{
    /// <summary>The event offering the potion. Its owner is the recipient. Both may be prediction copies.</summary>
    public EventModel Source { get; }

    /// <summary>
    /// Nonempty pool of canonical potions after the event's filters, in draw order.
    /// Each entry has equal weight, including repeated entries.
    /// </summary>
    public IReadOnlyList<PotionModel> Candidates { get; }

    internal UniformPotionContext(EventModel source, IReadOnlyList<PotionModel> candidates)
    {
        Source = source;
        Candidates = candidates;
    }

    bool IDecisionContext<PotionModel>.IsValidResult(PotionModel result) => Candidates.Contains(result);
}

/// <summary>Inputs to one combat potion drop roll. Borrow all objects read-only for this call.</summary>
public sealed class PotionRewardRollContext : IDecisionContext<bool>
{
    /// <summary>The recipient may be a prediction copy with the original player's <see cref="Player.NetId"/>.</summary>
    public Player Player { get; }

    /// <summary>Final drop threshold including the elite bonus, compared against a draw in [0, 1).</summary>
    public float Chance { get; }

    internal PotionRewardRollContext(Player player, float chance)
    {
        Player = player;
        Chance = chance;
    }

    bool IDecisionContext<bool>.IsValidResult(bool result) => true;
}

/// <summary>Inputs to one random potion reward. Borrow all objects read-only for this call.</summary>
public sealed class PotionRewardContext : IDecisionContext<PotionModel>
{
    /// <summary>The recipient may be a prediction copy with the original player's <see cref="Player.NetId"/>.</summary>
    public Player Player { get; }

    /// <summary>The full pool of eligible canonical potions before the rarity roll.</summary>
    public IReadOnlyList<PotionModel> Candidates { get; }

    internal PotionRewardContext(Player player, IReadOnlyList<PotionModel> candidates)
    {
        Player = player;
        Candidates = candidates;
    }

    bool IDecisionContext<PotionModel>.IsValidResult(PotionModel result) => Candidates.Contains(result);
}
