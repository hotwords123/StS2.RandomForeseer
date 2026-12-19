using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Api;

/// <summary>Maintains private decision state across the actions of one combat prediction.</summary>
public abstract class CombatDecisionProvider
{
    /// <summary>Chooses a random target from the supplied candidates, including single-candidate decisions.</summary>
    /// <remarks>When handling a choice, return the exact instance from the current candidate list.</remarks>
    public virtual Decision<Creature> PickTarget(RandomTargetContext context) =>
        Decision<Creature>.NotHandled;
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
