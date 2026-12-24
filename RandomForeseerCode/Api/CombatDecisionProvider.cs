using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Api;

/// <summary>Maintains private decision state across the actions of one combat prediction.</summary>
public abstract class CombatDecisionProvider
{
    /// <summary>Returns a provider at the current prediction point, or <see langword="null"/> if this provider cannot fork.</summary>
    /// <remarks>
    /// Leave this provider unchanged. Both paths may continue independently and fork again.
    /// Copy all mutable decision state. Stateless or immutable providers may return this instance.
    /// </remarks>
    public virtual CombatDecisionProvider? Fork() => null;

    /// <summary>Chooses a random target from the supplied candidates, including single-candidate decisions.</summary>
    /// <remarks>When handling a choice, return the exact instance from the current candidate list.</remarks>
    public virtual Decision<Creature> PickTarget(RandomTargetContext context) =>
        Decision<Creature>.NotHandled;

    /// <summary>Chooses a random orb before channeling it.</summary>
    /// <remarks>
    /// Return a canonical instance from <see cref="RandomOrbContext.Candidates"/>. Evoking an
    /// existing orb can trigger another selection before the chosen orb enters the queue.
    /// Use <see cref="OnRandomOrbChanneled"/> for state that advances only on success.
    /// </remarks>
    public virtual Decision<OrbModel> PickOrb(RandomOrbContext context) =>
        Decision<OrbModel>.NotHandled;

    /// <summary>Observes a successful random channel before the game's channel hooks run.</summary>
    /// <remarks>
    /// Every active combat provider receives this notification, including for default draws
    /// and choices made by other providers. A nested channel can complete before its parent.
    /// </remarks>
    /// <param name="context">The original selection context, even if this provider was never asked to choose.</param>
    /// <param name="orb">The newly enqueued prediction instance. Borrow it read-only for this call.</param>
    public virtual void OnRandomOrbChanneled(RandomOrbContext context, OrbModel orb)
    {
    }
}

/// <summary>Inputs to one random target selection. Borrow all objects read-only for this call.</summary>
public sealed class RandomTargetContext : IDecisionContext<Creature>
{
    /// <summary>
    /// The model directly responsible for this choice. Cards and orbs use the current prediction
    /// model, which may be a preview, a newly generated model, or an unchanged original.
    /// </summary>
    public AbstractModel Source { get; }

    /// <summary>
    /// A nonempty list of eligible targets in selection order. The same source can select enemies
    /// and allies in separate calls. Use this list as supplied. Health and other simulated values
    /// may be tracked separately from the creature instances.
    /// </summary>
    public IReadOnlyList<Creature> Candidates { get; }

    internal RandomTargetContext(AbstractModel source, IReadOnlyList<Creature> candidates)
    {
        Source = source;
        Candidates = candidates;
    }

    bool IDecisionContext<Creature>.IsValidResult(Creature result) => Candidates.Contains(result);
}

/// <summary>Inputs to one random orb selection. Borrow all objects read-only for this call.</summary>
public sealed class RandomOrbContext : IDecisionContext<OrbModel>
{
    /// <summary>The card or power requesting the orb. A card may be a prediction preview.</summary>
    public AbstractModel Source { get; }

    /// <summary>Canonical orbs in the order used by <see cref="OrbModel.GetRandomOrb"/>.</summary>
    public IReadOnlyList<OrbModel> Candidates { get; }

    internal RandomOrbContext(AbstractModel source, IReadOnlyList<OrbModel> candidates)
    {
        Source = source;
        Candidates = candidates;
    }

    bool IDecisionContext<OrbModel>.IsValidResult(OrbModel result) => Candidates.Contains(result);
}
