namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Builds a dictionary from copied keys/values using the original reviewed comparer.</summary>
/// <remarks>
/// Excluding either child drops the entry. Copy keys first so an excluded key skips the entire value graph.
/// A key copied before its value is excluded remains mapped for other references.
/// </remarks>
internal sealed class GraphDictionaryCopier<TKey, TValue> : IOwnedFieldCopier<Dictionary<TKey, TValue>>
    where TKey : notnull
{
    private GraphKeyPolicy<TKey> _keys;

    public OwnedFieldCopy<Dictionary<TKey, TValue>> OwnedCopy => CopyOwned;

    private static Dictionary<TKey, TValue>? CopyOwned(
        PredictionGraphCopier copier,
        Dictionary<TKey, TValue>? source,
        string edge) =>
        source is { Count: 0 } &&
        source.GetType() == typeof(Dictionary<TKey, TValue>) &&
        ReferenceEquals(source.Comparer, EqualityComparer<TKey>.Default)
            ? new Dictionary<TKey, TValue>()
            : copier.CopyOwned(source, edge);

    public object Allocate(object source)
    {
        var dictionary = (Dictionary<TKey, TValue>)source;
        return new Dictionary<TKey, TValue>(dictionary.Count, dictionary.Comparer);
    }

    public void Populate(object source, object clone, PredictionGraphCopier copier)
    {
        var dictionary = (Dictionary<TKey, TValue>)source;
        var destination = (Dictionary<TKey, TValue>)clone;
        var immediate = _keys.CanInsertImmediately(dictionary.Comparer, copier);
        if (dictionary.Count == 0)
        {
            return;
        }

        var shallowKeys = _keys.UseShallowCopy(copier.Policy);
        var pending = immediate
            ? null
            : new List<(int Index, (TKey Key, TValue Value) Entry)>(dictionary.Count);

        var index = 0;
        foreach (var (key, value) in dictionary)
        {
            var sourceIndex = index++;
            using var path = copier.EnterIndex(sourceIndex);
            var copiedKey = key;
            if ((!shallowKeys && !copier.TryCopyChild<TKey>(key, "Key", out copiedKey)) ||
                !copier.TryCopyChild(value, "Value", out var copiedValue))
            {
                continue;
            }

            if (pending == null)
            {
                destination.Add(copiedKey, copiedValue);
            }
            else
            {
                pending.Add((sourceIndex, (copiedKey, copiedValue)));
            }
        }

        if (pending is { Count: > 0 })
        {
            copier.DeferInsertions(destination, pending, static (target, entry) =>
                target.Add(entry.Key, entry.Value));
        }
    }
}
