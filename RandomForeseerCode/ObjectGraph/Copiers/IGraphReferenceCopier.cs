namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Copies an identity-bearing node, including a real boxed struct.</summary>
/// <remarks>
/// Use for special allocation, containers or boxed values. Source is non-null and must remain unchanged.
/// Adapters own their contents; field policies are not applied automatically. Do not retain the execution copier.
/// Propagate allocation and population failures to the root entry, which invalidates the scope.
/// </remarks>
internal interface IGraphReferenceCopier
{
    /// <summary>Creates a fresh, non-null object of the source's exact runtime type, without recursively copying children.</summary>
    /// <remarks>
    /// Ordinary copies register this identity before Populate. A field-owned copy is reached only
    /// through its owner.
    /// </remarks>
    object Allocate(object source);

    /// <summary>
    /// Copies contents into the allocated destination using the copier for recursive children.
    /// </summary>
    /// <remarks>
    /// Keep the destination identity. Recursive results may still be unfinished; do not run business methods on them.
    /// Use CopyChild for required references, CopyChildOrDefault for fixed slots, and TryCopyChild
    /// when exclusion skips an entry. Dictionary and set adapters may defer insertion until the
    /// current root's fields are complete. Key equality must be independent of pending entries.
    /// </remarks>
    void Populate(object source, object clone, PredictionGraphCopier copier);
}

internal delegate T? OwnedFieldCopy<T>(PredictionGraphCopier copier, T? source, string edge);

/// <summary>Provides a static copy method for owned fields declared as exactly <typeparamref name="T"/>.</summary>
/// <remarks>
/// The field plan binds the method only for unconditional cloning. Fall back to
/// <see cref="PredictionGraphCopier.CopyOwned{T}"/> for other runtime types or unsupported cases.
/// </remarks>
internal interface IOwnedFieldCopier<T> : IGraphReferenceCopier
{
    OwnedFieldCopy<T> OwnedCopy { get; }
}
