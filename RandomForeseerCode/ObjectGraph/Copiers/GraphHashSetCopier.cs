namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Builds a set from copied elements, preserving comparer semantics and element identities.</summary>
/// <remarks>
/// Iteration order, capacity and private storage are outside the copy contract.
/// Duplicate detection runs at the original element path even for deferred insertions.
/// </remarks>
internal sealed class GraphHashSetCopier<T> : IOwnedFieldCopier<HashSet<T>>
{
    private GraphKeyPolicy<T> _keys;

    public OwnedFieldCopy<HashSet<T>> OwnedCopy => CopyOwned;

    private static HashSet<T>? CopyOwned(PredictionGraphCopier copier, HashSet<T>? source, string edge) =>
        source is { Count: 0 } &&
        source.GetType() == typeof(HashSet<T>) &&
        ReferenceEquals(source.Comparer, EqualityComparer<T>.Default)
            ? new HashSet<T>()
            : copier.CopyOwned(source, edge);

    public object Allocate(object source)
    {
        var set = (HashSet<T>)source;
        return new HashSet<T>(set.Count, set.Comparer);
    }

    public void Populate(object source, object clone, PredictionGraphCopier copier)
    {
        var set = (HashSet<T>)source;
        var destination = (HashSet<T>)clone;
        var immediate = _keys.CanInsertImmediately(set.Comparer, copier);
        if (set.Count == 0)
        {
            return;
        }

        var shallowKeys = _keys.UseShallowCopy(copier.Policy);
        var pending = immediate
            ? null
            : new List<(int Index, T Entry)>(set.Count);

        var index = 0;
        foreach (var item in set)
        {
            var sourceIndex = index++;
            using var path = copier.EnterIndex(sourceIndex);
            var copy = item;
            if (shallowKeys)
            {
                // Hashing or equality can still fail at this element during insertion.
                copier.DescribeCurrent(item);
            }
            else if (!copier.TryCopyChild<T>(item, out copy))
            {
                continue;
            }

            if (pending == null)
            {
                Insert(destination, copy);
            }
            else
            {
                pending.Add((sourceIndex, copy));
            }
        }

        if (pending is { Count: > 0 })
        {
            copier.DeferInsertions(destination, pending, Insert);
        }
    }

    private static void Insert(HashSet<T> destination, T item)
    {
        if (!destination.Add(item))
        {
            throw new InvalidOperationException("Distinct set elements became equal during copying.");
        }
    }
}
