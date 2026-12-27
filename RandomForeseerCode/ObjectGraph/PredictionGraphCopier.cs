using System.Text;
using RandomForeseer.ObjectGraph.Copiers;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph;

/// <summary>Copies reference and value roots with one identity scope and policy.</summary>
/// <remarks>
/// Keep the source graph, policy and caller context stable across roots. Each root is fully populated
/// before Copy returns. Callers may then modify copies before requesting another root. Later roots reuse
/// registered copies in their current state. A copy failure invalidates the entire scope.
///
/// Traversal is synchronous, single-threaded DFS. Handlers recurse through CopyChild and must not retain
/// the copier. Recursive results may still be incomplete. Store them without inspecting business state
/// or publishing them. Dictionaries and sets may have pending entries until traversal of each root finishes.
/// </remarks>
internal sealed class PredictionGraphCopier
{
    private readonly List<PathSegment> _segments = [];
    private List<(PathSegment[] Path, Action Insert)>? _pendingCollections;

    internal PredictionObjectScope Scope { get; }
    internal GraphCopyPolicy Policy { get; }
    internal object? Context { get; }

    /// <summary>Creates a copier for a scope and stable policy, using cached emitted field executors.</summary>
    /// <remarks>
    /// Use one copier per scope; a stable policy can reuse bound plans across scopes with different contexts.
    /// The caller owns the scope and must keep the optional context data unchanged for this copier's lifetime.
    /// </remarks>
    public PredictionGraphCopier(PredictionObjectScope scope, GraphCopyPolicy policy, object? context = null)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(policy);
        Scope = scope;
        Policy = policy;
        Context = context;
    }

    /// <summary>Formats the current copy or insertion path on demand.</summary>
    public string GetPath()
    {
        if (_segments.Count == 0)
        {
            throw new InvalidOperationException("No active copy operation.");
        }

        var path = new StringBuilder();
        for (var i = 0; i < _segments.Count; i++)
        {
            _segments[i].AppendTo(path, i == 0);
        }

        return path.ToString();
    }

    /// <summary>Copies and populates a reachable root graph before returning; reuses prior copies in this scope.</summary>
    /// <typeparam name="T">The root's declared type, including nullable reference and nullable value types.</typeparam>
    /// <param name="source">The original value; null passes through and present nullable values follow the underlying type's rules.</param>
    /// <param name="path">The root label used in diagnostics.</param>
    /// <returns>The copied value or a reference explicitly shared by policy.</returns>
    /// <remarks>
    /// Call synchronously with an original root, outside any active copy operation. Existing copies are
    /// never refreshed from the source. Access field-owned copies through their owners because they have
    /// no identity mapping.
    /// Non-null references stay non-null on success; field nullability declarations are not validated.
    /// Handlers must recurse through CopyChild and propagate failures. Copy failure invalidates the scope.
    /// </remarks>
    public T Copy<T>(T source, string path = "$root")
    {
        Scope.ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(path);
        if (_segments.Count != 0)
        {
            throw new InvalidOperationException("Handlers must recurse through CopyChild, not the root Copy entry.");
        }

        _segments.Add(new PathSegment(Edge: path));
        try
        {
            var result = CopyChild(source);
            // Keys reached through cycles can still point at originals until their enclosing Populate returns.
            if (_pendingCollections != null)
            {
                foreach (var (collectionPath, insert) in _pendingCollections)
                {
                    _segments.Clear();
                    _segments.AddRange(collectionPath);
                    insert();
                }
            }

            return result;
        }
        catch (Exception exception) when (CaptureFailureBeforeUnwind(exception))
        {
            Scope.Dispose();
            throw;
        }
        finally
        {
            _pendingCollections?.Clear();
            _segments.Clear();
        }
    }

    /// <summary>Inserts the copied entries at their original indices after this root's field writes.</summary>
    internal void DeferInsertions<TCollection, TEntry>(
        TCollection destination,
        TEntry[] entries,
        Action<TCollection, TEntry> insert)
    {
        (_pendingCollections ??= []).Add(([.. _segments], () =>
        {
            for (var i = 0; i < entries.Length; i++)
            {
                using var path = EnterIndex(i);
                insert(destination, entries[i]);
            }
        }));
    }

    /// <summary>Copies a recursive value by its declared type within an active population phase.</summary>
    /// <returns>The copied value or a reference explicitly shared by policy.</returns>
    /// <remarks>
    /// Nullable storage is transparent: empty values pass through, present values recurse by their underlying declared type.
    /// Recursive results may have unfinished fields or pending dictionary and set entries.
    /// </remarks>
    public T CopyChild<T>(T source)
    {
        DescribeCurrent(source);

        if (!typeof(T).IsValueType)
        {
            return (T)CopyReference(source, trackIdentity: true)!;
        }

        if (NullableCopier<T>.Copy is { } copier)
        {
            return copier(this, source);
        }

        return Policy.GetPlan<T>().CopyValue(source, this);
    }

    /// <summary>
    /// See <see cref="CopyChild{T}(T)"/>. This overload enters a named child path for diagnostics.
    /// </summary>
    public T CopyChild<T>(T source, string edge)
    {
        using (EnterEdge(edge))
        {
            return CopyChild(source);
        }
    }

    /// <summary>
    /// See <see cref="CopyChild{T}(T)"/>. This overload enters an element path for diagnostics.
    /// </summary>
    public T CopyChild<T>(T source, int index)
    {
        using (EnterIndex(index))
        {
            return CopyChild(source);
        }
    }

    /// <summary>
    /// Copies a reference reached exclusively through its owning field for this capture.
    /// </summary>
    internal T CopyOwned<T>(T source, string edge) where T : class?
    {
        using (EnterEdge(edge))
        {
            DescribeCurrent(source);
            return (T)CopyReference(source, trackIdentity: false)!;
        }
    }

    /// <summary>Resolves a non-null object's action using this copier's policy and caller context without copying it.</summary>
    /// <remarks>
    /// May bind a type plan, but neither reads nor writes scope mappings and does not require an active copy operation.
    /// Each selector receives a fresh selection for this source. Queries must not form a recursive cycle of decisions.
    /// </remarks>
    public GraphReferenceAction GetReferenceAction(object source)
    {
        var (_, strategy) = Policy.GetPlan(source.GetType()).ReferenceRule;
        return strategy.Select(new GraphReferenceSelection(source, this));
    }

    /// <summary>Enters a named child path for a synchronous block of validation or copying.</summary>
    internal PathScope EnterEdge(string edge)
    {
        _segments.Add(new PathSegment(Edge: edge));
        return new PathScope(this);
    }

    /// <summary>Enters an element path covering validation, recursive copying and insertion diagnostics.</summary>
    internal PathScope EnterIndex(int index)
    {
        _segments.Add(new PathSegment(Index: index));
        return new PathScope(this);
    }

    /// <summary>Restores the parent DFS path without allocating a per-edge context.</summary>
    /// <remarks>Use only as a local using variable; scopes must be disposed once, in LIFO order.</remarks>
    internal readonly ref struct PathScope(PredictionGraphCopier copier)
    {
        /// <summary>Pops the segment entered by this scope after nested scopes have exited.</summary>
        public void Dispose() => copier._segments.RemoveAt(copier._segments.Count - 1);
    }

    /// <summary>Creates a rejection exception identifying the current copy path.</summary>
    internal NotSupportedException Unsupported(string message) => new($"{GetPath()}: {message}");

    /// <summary>Records an inspected value without copying it, for validation failures.</summary>
    internal void DescribeCurrent<T>(T source)
    {
        var type = typeof(T).IsValueType ? typeof(T) : source?.GetType();
        _segments[^1] = _segments[^1] with { RuntimeType = type };
    }

    private bool CaptureFailureBeforeUnwind(Exception exception)
    {
        // The root filter runs before nested finally blocks pop the path. Always handle the
        // original failure, even if diagnostics cannot be attached, so the scope is invalidated.
        try
        {
            if (GraphCopyFailure.Find(exception) != null)
            {
                return true;
            }

            var path = new StringBuilder();
            var nodes = new List<GraphCopyFailure.Node>(_segments.Count);
            for (var i = 0; i < _segments.Count; i++)
            {
                var segment = _segments[i];
                segment.AppendTo(path, i == 0);
                var type = segment.RuntimeType;
                if (type == null)
                {
                    continue;
                }

                nodes.Add(new GraphCopyFailure.Node(
                    path.ToString(),
                    type.FullName ?? type.Name,
                    type.Assembly.FullName ?? type.Assembly.GetName().Name));
            }

            new GraphCopyFailure(path.ToString(), nodes).AttachTo(exception);
        }
        catch (Exception)
        {
            // Diagnostics must never replace the original copy failure or prevent scope invalidation.
        }

        return true;
    }

    private readonly record struct PathSegment(string? Edge = null, int? Index = null, Type? RuntimeType = null)
    {
        public void AppendTo(StringBuilder path, bool root)
        {
            if (root)
            {
                path.Append(Edge);
            }
            else if (Edge != null)
            {
                path.Append('.').Append(Edge);
            }
            else
            {
                path.Append('[').Append(Index).Append(']');
            }
        }
    }

    /// <summary>Shares or clones an identity-bearing reference, including a real box; null passes through.</summary>
    /// <remarks>Called during population only. Inline-value reflection boxes must use the typed value path instead.</remarks>
    private object? CopyReference(object? source, bool trackIdentity)
    {
        if (source == null)
        {
            return null;
        }

        if (trackIdentity && Scope.TryGetClone(source, out var existing))
        {
            return existing;
        }

        var (ruleId, strategy) = Policy.GetPlan(source.GetType()).ReferenceRule;
        var action = strategy.Select(new GraphReferenceSelection(source, this));

        switch (action)
        {
            case GraphReferenceAction.Share:
                return source;

            case GraphReferenceAction.Clone:
                var handler = strategy.Copier!;
                var clone = handler.Allocate(source);
                if (trackIdentity)
                {
                    Scope.Register(source, clone);
                }

                handler.Populate(source, clone, this);
                return clone;

            case GraphReferenceAction.Reject:
                throw Unsupported($"Reference {source.GetType()} is rejected by {ruleId}.");

            default:
                throw new InvalidOperationException($"{GetPath()}: invalid reference action {action}.");
        }
    }

    /// <summary>
    /// Applies bound field/value rules to a same-type shallow copy without replacing its identity.
    /// </summary>
    /// <remarks>Population phase only. Neither source nor clone may be null; propagate failures to the root entry.</remarks>
    internal void PopulateFields(object source, object clone)
    {
        Policy.GetPlan(source.GetType()).PopulateObject(source, clone, this);
    }
}
