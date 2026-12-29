using System.Diagnostics.CodeAnalysis;

namespace RandomForeseer.ObjectGraph;

/// <summary>Maps source instances to the objects used in a prediction and back.</summary>
/// <remarks>
/// Explicitly registered shared instances map to themselves in both directions. Policy sharing and
/// inline values create no mapping. Queries never copy or populate objects.
/// Use one stable copier/policy per scope. All queries require non-null arguments and fail after disposal.
/// </remarks>
internal sealed class PredictionObjectScope(int capacity) : IDisposable
{
    private readonly Dictionary<object, object> _sourceToClone = new(capacity, ReferenceEqualityComparer.Instance);
    private Dictionary<object, object>? _cloneToSource;
    private bool _disposed;

    public PredictionObjectScope() : this(0)
    {
    }

    /// <summary>Registers a same-type mapping, including an explicit mapping to the source itself.</summary>
    /// <remarks>Framework only. Both arguments must be non-null, with no existing source or destination mapping.</remarks>
    internal void Register(object source, object destination)
    {
        if (source.GetType() != destination.GetType())
        {
            throw new ArgumentException("The source and destination must be of the same type.");
        }

        _sourceToClone.Add(source, destination);
        _cloneToSource?.Add(destination, source);
    }

    public T GetClone<T>(T source) where T : class
    {
        ThrowIfDisposed();

        return _sourceToClone.TryGetValue(source, out var result)
            ? (T)result
            : throw new InvalidOperationException("The input was not captured by this scope.");
    }

    public T GetSource<T>(T clone) where T : class
    {
        ThrowIfDisposed();

        return GetReverseIndex().TryGetValue(clone, out var result)
            ? (T)result
            : throw new InvalidOperationException("The input was not captured by this scope.");
    }

    public bool TryGetClone<T>(T source, [NotNullWhen(true)] out T? clone) where T : class
    {
        ThrowIfDisposed();

        if (_sourceToClone.TryGetValue(source, out var result))
        {
            clone = (T)result;
            return true;
        }

        clone = null;
        return false;
    }

    public bool TryGetSource<T>(T clone, [NotNullWhen(true)] out T? source) where T : class
    {
        ThrowIfDisposed();

        if (GetReverseIndex().TryGetValue(clone, out var result))
        {
            source = (T)result;
            return true;
        }

        source = null;
        return false;
    }

    private Dictionary<object, object> GetReverseIndex()
    {
        if (_cloneToSource == null)
        {
            var index = new Dictionary<object, object>(_sourceToClone.Count, ReferenceEqualityComparer.Instance);
            foreach (var (source, clone) in _sourceToClone)
            {
                index.Add(clone, source);
            }

            _cloneToSource = index;
        }

        return _cloneToSource;
    }

    internal void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    public void Dispose()
    {
        _disposed = true;
        _sourceToClone.Clear();
        _cloneToSource?.Clear();
    }
}
