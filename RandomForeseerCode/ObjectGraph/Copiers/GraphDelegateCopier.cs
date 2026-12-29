using System.Reflection;
using System.Runtime.CompilerServices;
using RandomForeseer.ObjectGraph.Policies;
using RandomForeseer.Utils;

namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Preserves delegate bindings while remapping captured objects and multicast entries.</summary>
/// <remarks>Supports CoreCLR 9–11 and Mono 9 layouts. Clone retains method pointers and runtime binding metadata.</remarks>
internal sealed class GraphDelegateCopier : IGraphReferenceCopier
{
    private delegate void PopulateDelegate(Delegate source, Delegate clone, PredictionGraphCopier copier);

    private static readonly PopulateDelegate Populator = SelectPopulator();

    public static GraphReferenceStrategy Strategy { get; } =
        GraphReferenceStrategy.Choose(Select, new GraphDelegateCopier());

    public object Allocate(object source) => ((Delegate)source).Clone();

    public void Populate(object source, object clone, PredictionGraphCopier copier)
        => Populator((Delegate)source, (Delegate)clone, copier);

    private static void PopulateCoreClr(Delegate source, Delegate clone, PredictionGraphCopier copier)
    {
        // CoreCLR can store the delegate itself in _target. The already-registered clone resolves this back-reference.
        Target(clone) = copier.CopyChild(Target(source), "Target");
        InvocationList((MulticastDelegate)clone) =
            copier.CopyChild(InvocationList((MulticastDelegate)source), "InvocationList");
    }

    private static void PopulateCoreClr11(Delegate source, Delegate clone, PredictionGraphCopier copier)
    {
        Target(clone) = copier.CopyChild(Target(source), "Target");
        if (source.HasSingleTarget)
        {
            // Single-cast delegates use _helperObject for runtime metadata.
            return;
        }

        // The backing array can contain callbacks appended to another delegate sharing the same storage.
        using var listPath = copier.EnterEdge("InvocationList");
        var entries = source.GetInvocationList();
        for (var i = 0; i < entries.Length; i++)
        {
            using var path = copier.EnterIndex(i);
            entries[i] = copier.CopyChild(entries[i]);
        }

        // Keep the registered clone and its invocation count. Let CoreCLR build the private Wrapper[].
        HelperObject(clone) = HelperObject(Delegate.Combine(entries)!);
    }

    private static void PopulateMono(Delegate source, Delegate clone, PredictionGraphCopier copier)
    {
        Target(clone) = copier.CopyChild(Target(source), "Target");
        MonoInvocationList((MulticastDelegate)clone) =
            copier.CopyChild(MonoInvocationList((MulticastDelegate)source), "InvocationList");
    }

    private static PopulateDelegate SelectPopulator()
    {
        // Keep accessors for different layouts in separate methods so the JIT only resolves the active layout.
        if (HasField(typeof(Delegate), "_target", typeof(object)))
        {
            if (HasField(typeof(MulticastDelegate), "_invocationList", typeof(object)))
            {
                return PopulateCoreClr;
            }

            if (HasField(typeof(Delegate), "_helperObject", typeof(object)))
            {
                return PopulateCoreClr11;
            }

            if (HasField(typeof(MulticastDelegate), "delegates", typeof(Delegate[])))
            {
                return PopulateMono;
            }
        }

        return static (_, _, copier) => throw copier.Unsupported("Unsupported runtime delegate layout.");

        static bool HasField(Type declaringType, string name, Type fieldType) => declaringType
            .GetField(name, ReflectionFlags.NonPublicInstance | BindingFlags.DeclaredOnly)?.FieldType == fieldType;
    }

    /// <summary>Shares a delegate when every invocation target is null or selected for sharing by the same copier.</summary>
    private static GraphReferenceAction Select(GraphReferenceSelection selection)
    {
        foreach (var callback in Delegate.EnumerateInvocationList(selection.GetSource<Delegate>()))
        {
            if (callback.Target is { } target && selection.GetReferenceAction(target) != GraphReferenceAction.Share)
            {
                return GraphReferenceAction.Clone;
            }
        }

        return GraphReferenceAction.Share;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_target")]
    private static extern ref object? Target(Delegate source);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_invocationList")]
    private static extern ref object? InvocationList(MulticastDelegate source);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_helperObject")]
    private static extern ref object? HelperObject(Delegate source);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "delegates")]
    private static extern ref Delegate[]? MonoInvocationList(MulticastDelegate source);
}
