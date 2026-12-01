using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph;

/// <summary>Captures a model's current data with shared external combat/run context and no gameplay clone hooks.</summary>
/// <remarks>
/// Clones the mutable root, its current card affliction and reachable mutable enchantments bound to the root card.
/// Keep those attachment and ownership links stable until capture returns.
/// Model-owned data, collections and callbacks follow the snapshot policy;
/// getters can still read live state through shared context. Uninitialized fields remain lazy and events are cleared.
/// Each capture has a new identity scope; cached policies and their plans are for synchronous, single-threaded use.
/// </remarks>
internal static class ModelSnapshotCopier
{
    public static GraphCopyPolicy Policy { get; } = new(
        referenceRules:
        [
            new(
                "snapshot.model",
                type => typeof(AbstractModel).IsAssignableFrom(type),
                GraphReferenceStrategy.Choose(selection => selection.GetContext<SnapshotContext>().Select(selection))),
            new(
                "snapshot.context",
                type =>
                    typeof(Player).IsAssignableFrom(type) ||
                    typeof(Creature).IsAssignableFrom(type) ||
                    typeof(IRunState).IsAssignableFrom(type) ||
                    typeof(ICombatState).IsAssignableFrom(type) ||
                    typeof(CardPile).IsAssignableFrom(type),
                GraphReferenceStrategy.Share),
            CommonGraphRules.ShareVisualResource
        ],
        fieldRules:
        [
            CommonGraphRules.KeepVisualResource,
            CommonGraphRules.ResetGodotObject,
            CommonGraphRules.ResetGameExecutionContext,
            CommonGraphRules.ResetRuntimeExecutionState
        ],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

    public static T Copy<T>(T source) where T : AbstractModel
    {
        ArgumentNullException.ThrowIfNull(source);
        using var scope = new PredictionObjectScope();
        return new PredictionGraphCopier(scope, Policy, new SnapshotContext(source)).Copy(source);
    }

    private sealed class SnapshotContext(AbstractModel root)
    {
        public GraphReferenceAction Select(GraphReferenceSelection selection)
        {
            var source = selection.GetSource<AbstractModel>();
            return source switch
            {
                { IsMutable: false } => GraphReferenceAction.Share,
                _ when source == root => GraphReferenceAction.Clone,
                EnchantmentModel enchantment when enchantment.Card == root => GraphReferenceAction.Clone,
                AfflictionModel affliction when affliction.Card == root => GraphReferenceAction.Clone,
                _ => GraphReferenceAction.Share
            };
        }
    }
}
