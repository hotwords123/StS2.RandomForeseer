using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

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

    /// <summary>Chooses the replacement potion and its price in a single decision.</summary>
    /// <remarks>Random Foreseer applies merchant price modifiers after accepting the result.</remarks>
    public virtual Decision<PotionRestockResult> RestockPotion(PotionRestockContext context) =>
        Decision<PotionRestockResult>.NotHandled;

    /// <summary>Chooses one potion for an event that samples its pool without a rarity roll.</summary>
    /// <remarks>Return a canonical instance from the supplied candidates.</remarks>
    public virtual Decision<PotionModel> PickUniformPotion(UniformPotionContext context) =>
        Decision<PotionModel>.NotHandled;

    /// <summary>Decides whether combat rewards include a random potion.</summary>
    /// <remarks>
    /// Forced drops bypass this roll. Random Foreseer updates the predicted odds after the roll
    /// and calls <see cref="PickPotionReward"/> separately when the reward is populated.
    /// </remarks>
    public virtual Decision<bool> RollPotionReward(PotionRewardRollContext context) =>
        Decision<bool>.NotHandled;

    /// <summary>Chooses a potion when a random potion reward is generated.</summary>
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

/// <summary>Inputs to one uniform event draw. Borrow all objects read-only for this call.</summary>
public sealed class UniformPotionContext : IDecisionContext<PotionModel>
{
    /// <summary>The event offering the potion. Its owner is the recipient.</summary>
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
