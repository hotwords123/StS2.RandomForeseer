namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Builds a set from copied elements, preserving comparer semantics and element identities.</summary>
/// <remarks>
/// Iteration order, capacity and private storage are outside the copy contract.
/// Duplicate detection runs at the original element path even for deferred insertions.
/// </remarks>
internal sealed class GraphHashSetCopier<T> : IGraphReferenceCopier
{
    private GraphKeyPolicy<T> _keys;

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
        var pending = immediate || set.Count == 0
            ? null
            : new T[set.Count];

        var index = 0;
        foreach (var item in set)
        {
            using var path = copier.EnterIndex(index);
            var copy = copier.CopyChild(item);
            if (pending == null)
            {
                Insert(destination, copy);
            }
            else
            {
                pending[index] = copy;
            }

            index++;
        }

        if (pending != null)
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
