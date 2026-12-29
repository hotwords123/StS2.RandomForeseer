using RandomForeseer.Api;
using RandomForeseer.Telemetry;

namespace RandomForeseer.Common;

/// <summary>Ordered, prediction-local instances of the factories registered at the start of an attempt.</summary>
internal sealed class DecisionProviders<TProvider>
    where TProvider : class, IDecisionProvider<TProvider>
{
    private readonly List<ProviderSlot> _providers;

    private DecisionProviders(List<ProviderSlot> providers)
    {
        _providers = providers;
    }

    public static DecisionProviders<TProvider>? Create<TState>(
        List<Func<TState, TProvider?>> factories,
        TState source)
    {
        if (factories.Count == 0)
        {
            return null;
        }

        return new DecisionProviders<TProvider>(BindAll(factories, source));

        // Keep the capture inside BindAll so the empty path allocates no closure.
        static List<ProviderSlot> BindAll(List<Func<TState, TProvider?>> factories, TState state) =>
            factories.ConvertAll(factory => new ProviderSlot(() => factory(state)));
    }

    /// <summary>Captures each provider independently, preserving failed slots in registration order.</summary>
    public DecisionProviders<TProvider> Fork() => new(_providers.ConvertAll(static slot => slot.Fork()));

    public Decision<T> Invoke<TContext, T>(
        TContext context,
        Func<TProvider, TContext, Decision<T>> decide)
        where TContext : IDecisionContext<T>
    {
        foreach (var instance in _providers)
        {
            // Skipping a failed slot could turn a handled decision into a default RNG draw.
            if (instance.Failed)
            {
                return Decision<T>.Unsupported;
            }

            try
            {
                if (instance.GetOrCreate() is not { } provider)
                {
                    continue;
                }

                var decision = decide(provider, context);
                switch (decision.Kind)
                {
                    case DecisionKind.NotHandled:
                        continue;

                    case DecisionKind.Handled when !context.IsValidResult(decision.Value):
                        Entry.Logger.Warn($"{provider.GetType()} returned an invalid value for {typeof(TContext).Name}.");
                        return Decision<T>.Unsupported;

                    default:
                        return decision;
                }
            }
            catch (Exception ex)
            {
                // Provider failures must not trigger a backend retry or a default RNG draw.
                ReportFailure(ex, typeof(TContext).Name);
                return Decision<T>.Unsupported;
            }
        }

        return Decision<T>.NotHandled;
    }

    /// <summary>Notifies every available provider. Returns false on any failed slot or notification.</summary>
    public bool Notify<TContext, TValue>(
        TContext context,
        TValue value,
        Action<TProvider, TContext, TValue> notify)
    {
        var success = true;
        foreach (var instance in _providers)
        {
            if (instance.Failed)
            {
                success = false;
                continue;
            }

            try
            {
                // An earlier provider may have handled every decision so far.
                if (instance.GetOrCreate() is { } provider)
                {
                    notify(provider, context, value);
                }
            }
            catch (Exception ex)
            {
                ReportFailure(ex, $"{typeof(TContext).Name}.Notify");
                success = false;
            }
        }

        return success;
    }

    internal static void ReportFailure(Exception ex, string operation)
    {
        Entry.Logger.Warn($"Decision provider failed for {operation}: {ex}");
        ModTelemetry.CaptureException(ex, "prediction_api", operation);
    }

    private sealed class ProviderSlot(Func<TProvider?>? factory, TProvider? provider = null)
    {
        private Func<TProvider?>? _factory = factory;
        private TProvider? _provider = provider;

        public bool Failed { get; private set; }

        public TProvider? GetOrCreate()
        {
            if (_factory is { } create)
            {
                _factory = null;
                try
                {
                    _provider = create();
                }
                catch
                {
                    Failed = true;
                    throw;
                }
            }

            return _provider;
        }

        public ProviderSlot Fork()
        {
            if (_provider == null)
            {
                // Preserve lazy factories, opt-outs and earlier failures across further forks.
                return new ProviderSlot(_factory) { Failed = this.Failed };
            }

            try
            {
                if (_provider.Fork() is { } copy)
                {
                    return new ProviderSlot(null, copy);
                }
            }
            catch (Exception ex)
            {
                ReportFailure(ex, $"{typeof(TProvider).Name}.Fork");
            }

            // Recreating the provider would lose decisions already made on the parent path.
            return new ProviderSlot(null) { Failed = true };
        }
    }
}
