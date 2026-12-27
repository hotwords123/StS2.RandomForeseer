namespace RandomForeseer.ObjectGraph.Copiers;

/// <summary>Gives each source slot an independent prediction slot without its change handler.</summary>
/// <remarks>
/// Prediction starts a new operation. Mods use these slots for reentrancy guards and intermediate
/// results scoped to the live operation. Inheriting them could suppress a predicted hook or let it
/// consume a stale result. Start at default(T) and keep prediction writes local to the new slot.
/// The original handler could call back into live state.
/// </remarks>
internal sealed class GraphAsyncLocalCopier<T> : IGraphReferenceCopier
{
    public object Allocate(object source) => new AsyncLocal<T>();

    public void Populate(object source, object clone, PredictionGraphCopier copier)
    {
        // Leave Value unset. Even assigning default can register the slot in the current ExecutionContext.
    }
}
