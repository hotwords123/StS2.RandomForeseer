using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Common;

namespace RandomForeseer.Api;

/// <summary>Maintains private run decision state across one prediction, in or out of combat.</summary>
public abstract class RunDecisionProvider : IDecisionProvider<RunDecisionProvider>
{
    /// <summary>Returns a provider at the current prediction point, or <see langword="null"/> if this provider cannot fork.</summary>
    /// <remarks>
    /// Leave this provider unchanged. Both paths may continue independently and fork again.
    /// Copy all mutable decision state. Stateless or immutable providers may return this instance.
    /// </remarks>
    public virtual RunDecisionProvider? Fork() => null;

    /// <summary>Chooses a random potion to add directly to the player's belt, including during combat.</summary>
    /// <remarks>
    /// Return a canonical instance from <see cref="RandomPotionContext.Candidates"/>. The grant can
    /// still fail. See <see cref="OnRandomPotionProcured"/> for successful grants.
    /// </remarks>
    public virtual Decision<PotionModel> PickRandomPotion(RandomPotionContext context) =>
        Decision<PotionModel>.NotHandled;

    /// <summary>Observes a potion entering the belt after a <see cref="PickRandomPotion"/> choice.</summary>
    /// <remarks>
    /// All active run providers receive this notification before acquisition hooks, including for default
    /// draws and choices by other providers. Some previews assume the player freed a slot before use.
    /// </remarks>
    /// <param name="context">The original selection context for this potion.</param>
    /// <param name="potion">The acquired prediction instance. Borrow it read-only for this call.</param>
    public virtual void OnRandomPotionProcured(RandomPotionContext context, PotionModel potion)
    {
    }

    /// <summary>Handles the potion grants from <see cref="AlchemicalCoffer"/> or <see cref="PhialHolster"/>.</summary>
    /// <remarks>
    /// The relic has already added its potion slots. Return a handler to control the order of
    /// draws and acquisition attempts for the entire batch. Each <see cref="RandomPotionBatch.TryProcure"/>
    /// call reports its own result. Batch grants bypass <see cref="PickRandomPotion"/> and
    /// <see cref="OnRandomPotionProcured"/>.
    /// </remarks>
    public virtual Decision<RandomPotionBatchHandler> ProcureRandomPotions(RandomPotionBatchContext context) =>
        Decision<RandomPotionBatchHandler>.NotHandled;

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

/// <summary>Inputs to one direct potion grant. Borrow all objects read-only for this call.</summary>
public sealed class RandomPotionContext : IDecisionContext<PotionModel>
{
    /// <summary>The model granting the potion. It may be a prediction copy or a newly generated model.</summary>
    public AbstractModel Source { get; }

    /// <summary>
    /// The recipient, who may differ from the source's owner. A prediction copy retains the
    /// original player's <see cref="Player.NetId"/>.
    /// </summary>
    /// <remarks>
    /// <see cref="Player.PotionSlots"/> may still reflect the live belt. Use
    /// <see cref="RunDecisionProvider.OnRandomPotionProcured"/> to observe successful grants.
    /// </remarks>
    public Player Player { get; }

    /// <summary>Eligible canonical potions after source-specific filtering, before the rarity roll.</summary>
    /// <remarks>
    /// <see cref="Alchemize"/> restricts the pool to potions eligible for combat generation.
    /// <see cref="EntropicBrew"/> uses the full pool even in combat.
    /// </remarks>
    public IReadOnlyList<PotionModel> Candidates { get; }

    internal RandomPotionContext(AbstractModel source, Player player, IReadOnlyList<PotionModel> candidates)
    {
        Source = source;
        Player = player;
        Candidates = candidates;
    }

    bool IDecisionContext<PotionModel>.IsValidResult(PotionModel result) => Candidates.Contains(result);
}

/// <summary>Inputs to one relic's potion batch. Borrow the inputs read-only through handler execution.</summary>
public sealed class RandomPotionBatchContext : IDecisionContext<RandomPotionBatchHandler>
{
    /// <summary>The relic granting the potions. This may be a prediction copy.</summary>
    public RelicModel Source { get; }

    /// <summary>The recipient after gaining potion slots. A prediction copy retains the original <see cref="Player.NetId"/>.</summary>
    public Player Player => Source.Owner;

    /// <summary>Maximum number of acquisition attempts, including failed attempts.</summary>
    public int Count { get; }

    /// <summary>Full pool of canonical potions before rarity rolls and batch exclusions.</summary>
    public IReadOnlyList<PotionModel> Candidates { get; }

    internal RandomPotionBatchContext(RelicModel source, int count, IReadOnlyList<PotionModel> candidates)
    {
        Source = source;
        Count = count;
        Candidates = candidates;
    }

    bool IDecisionContext<RandomPotionBatchHandler>.IsValidResult(RandomPotionBatchHandler? result) => result != null;
}

/// <summary>Chooses potions and attempts grants synchronously, in the order determined by the handler.</summary>
/// <remarks>Returning ends the batch. Unused attempts are discarded. Successful grants remain in the prediction.</remarks>
public delegate void RandomPotionBatchHandler(RandomPotionBatch batch);

/// <summary>Grants potions on the prediction copy during one <see cref="RandomPotionBatchHandler"/> call.</summary>
public sealed class RandomPotionBatch
{
    private readonly IReadOnlyList<PotionModel> _candidates;
    private readonly int _count;
    private Func<PotionModel, int, bool>? _tryProcure;
    private int _index;

    private RandomPotionBatch(RandomPotionBatchContext context, Func<PotionModel, int, bool> tryProcure)
    {
        _candidates = context.Candidates;
        _count = context.Count;
        _tryProcure = tryProcure;
    }

    /// <summary>Attempts to add one potion to the recipient's belt. A failed grant still consumes an attempt.</summary>
    /// <remarks>
    /// <see cref="AlchemicalCoffer"/> targets each newly added slot in order.
    /// <see cref="PhialHolster"/> uses the first free slot on each attempt.
    /// </remarks>
    /// <param name="potion">A canonical instance from <see cref="RandomPotionBatchContext.Candidates"/>.</param>
    /// <returns>True if the potion entered the belt.</returns>
    /// <exception cref="ArgumentException">The potion is outside the supplied pool.</exception>
    /// <exception cref="InvalidOperationException">The batch has ended or run out of attempts.</exception>
    public bool TryProcure(PotionModel potion)
    {
        var procure = _tryProcure ?? throw new InvalidOperationException("The potion batch has ended.");
        if (_index >= _count)
        {
            throw new InvalidOperationException("No potion attempts remaining.");
        }

        if (!_candidates.Contains(potion))
        {
            throw new ArgumentException("Expected a canonical potion from the batch pool.", nameof(potion));
        }

        return procure(potion, _index++);
    }

    internal static void Execute(
        RandomPotionBatchContext context,
        RandomPotionBatchHandler handler,
        Func<PotionModel, int, bool> tryProcure)
    {
        var batch = new RandomPotionBatch(context, tryProcure);
        try
        {
            handler(batch);
        }
        catch (Exception ex)
        {
            // A partially executed handler may already have granted potions. Never retry it.
            DecisionProviders<RunDecisionProvider>.ReportFailure(ex, nameof(RandomPotionBatchHandler));
        }
        finally
        {
            batch._tryProcure = null;
        }
    }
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
