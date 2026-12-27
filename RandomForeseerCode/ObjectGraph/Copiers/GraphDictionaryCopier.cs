namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Builds a dictionary from copied keys/values using the original reviewed comparer.</summary>
/// <remarks>Copy children at their original paths even when insertion waits for field remapping.</remarks>
internal sealed class GraphDictionaryCopier<TKey, TValue> : IGraphReferenceCopier where TKey : notnull
{
    private GraphKeyPolicy<TKey> _keys;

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
        var pending = immediate || dictionary.Count == 0
            ? null
            : new (TKey Key, TValue Value)[dictionary.Count];

        var index = 0;
        foreach (var (key, value) in dictionary)
        {
            using var path = copier.EnterIndex(index);
            var copiedKey = copier.CopyChild(key, "Key");
            var copiedValue = copier.CopyChild(value, "Value");
            if (pending == null)
            {
                destination.Add(copiedKey, copiedValue);
            }
            else
            {
                pending[index] = (copiedKey, copiedValue);
            }

            index++;
        }

        if (pending != null)
        {
            copier.DeferInsertions(destination, pending, static (target, entry) =>
                target.Add(entry.Key, entry.Value));
        }
    }
}
