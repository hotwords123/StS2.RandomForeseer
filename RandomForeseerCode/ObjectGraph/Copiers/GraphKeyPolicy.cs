using System.Runtime.CompilerServices;
using RandomForeseer.ObjectGraph.Metadata;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Determines how to copy keys and when to insert them for an entire dictionary or set.</summary>
/// <remarks>
/// Each collection copier belongs to one copy policy. Key reuse depends only on the type plan.
/// A key with identity equality can be hashed immediately but may still need a prediction-local copy.
///
/// Reference identity and ordinal string comparers always allow immediate insertion. Other custom
/// comparers are unsupported, even on empty collections.
///
/// Default equality permits immediate hashing of reference-free or unchanged inline values, value
/// tuples whose members qualify recursively, ordinary identity classes and statically shared classes.
/// Trust subclasses to preserve hash readiness, including subclasses of non-sealed shared records.
/// Actual copying still follows the runtime type. A subclass hashing unfinished fields can break lookup.
///
/// Object, interfaces and other unresolved declarations wait for the root's field writes, including
/// remapping records, delegate targets and boxes. Equality and hashing must be independent of pending
/// entries and remain stable after insertion. Copy rules must preserve equality between keys.
/// </remarks>
internal struct GraphKeyPolicy<T>
{
    private bool? _useShallowCopy;
    private bool? _defaultImmediate;

    public bool UseShallowCopy(GraphCopyPolicy policy) =>
        _useShallowCopy ??= policy.GetPlan<T>().UseShallowCopy;

    public bool CanInsertImmediately(IEqualityComparer<T> comparer, PredictionGraphCopier copier)
    {
        if (ReferenceEquals(comparer, EqualityComparer<T>.Default))
        {
            return _defaultImmediate ??= CanHashImmediately(typeof(T), copier.Policy);
        }

        if (ReferenceEquals(comparer, ReferenceEqualityComparer.Instance) ||
            ReferenceEquals(comparer, StringComparer.Ordinal) ||
            ReferenceEquals(comparer, StringComparer.OrdinalIgnoreCase))
        {
            return true;
        }

        using (copier.EnterEdge("Comparer"))
        {
            copier.DescribeCurrent(comparer);
            throw copier.Unsupported($"Unsupported comparer for {typeof(T)}.");
        }
    }

    private static bool CanHashImmediately(Type type, GraphCopyPolicy policy)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        if (type == typeof(object) || type.IsInterface)
        {
            return false;
        }

        var plan = policy.GetPlan(type);
        if (!type.IsValueType)
        {
            return GraphTypeTraits.HasIdentityEquality(type) ||
                   plan.ReferenceRule.Strategy.StaticAction == GraphReferenceAction.Share;
        }

        return plan.IsReferenceFree || plan.UseShallowCopy ||
               (type.Assembly == typeof(ValueTuple).Assembly && typeof(ITuple).IsAssignableFrom(type) &&
                type.GetGenericArguments().All(member => CanHashImmediately(member, policy)));
    }
}
