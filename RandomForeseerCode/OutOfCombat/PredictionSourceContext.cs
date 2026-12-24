using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Utils;

namespace RandomForeseer.OutOfCombat;

/// <summary>
/// Tracks the action that opens a selection screen or reward page across asynchronous continuations.
/// Nested actions temporarily replace the source for their own continuations.
/// </summary>
internal static class PredictionSourceContext
{
    private static readonly AsyncLocal<PredictionSource?> Current = new();

    public static PredictionSource? CurrentSource => Current.Value;

    public static IDisposable EnterRelic(RelicModel relic)
    {
        return Enter(new PredictionSource.Relic(relic));
    }

    public static IDisposable? EnterEventOption(EventOption option)
    {
        return EventOptionEventModelMap.TryGetEvent(option, out var eventModel)
            ? Enter(new PredictionSource.Event(eventModel, option))
            : null;
    }

    public static IDisposable EnterBlitzMerchant(BlitzMerchantCardTransformEntry entry)
    {
        return Enter(new PredictionSource.BlitzMerchant(entry));
    }

    private static IDisposable Enter(PredictionSource source)
    {
        var previous = Current.Value;
        Current.Value = source;
        return new DisposableAction(() => Current.Value = previous);
    }
}

internal abstract record PredictionSource
{
    internal sealed record Relic(RelicModel Model) : PredictionSource;

    internal sealed record Event(EventModel Model, EventOption Option) : PredictionSource;

    internal sealed record BlitzMerchant(BlitzMerchantCardTransformEntry Entry) : PredictionSource;
}
