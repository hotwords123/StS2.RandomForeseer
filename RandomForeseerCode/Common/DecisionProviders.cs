using System.Diagnostics.CodeAnalysis;
using RandomForeseer.Api;
using RandomForeseer.Telemetry;

namespace RandomForeseer.Common;

internal static class DecisionProviders
{
    extension<TProvider>(DecisionProviders<TProvider>? providers)
        where TProvider : class, IDecisionProvider<TProvider>
    {
        /// <summary>Returns whether prediction can continue on an independent branch.</summary>
        /// <remarks>With no registered providers, the fork succeeds and the branch stays null.</remarks>
        public bool TryFork(out DecisionProviders<TProvider>? branch)
        {
            if (providers == null)
            {
                branch = null;
                return true;
            }

            return providers.TryForkCore(out branch);
        }
    }
}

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

    /// <summary>Captures all active providers at this point or abandons the new branch as a whole.</summary>
    internal bool TryForkCore([NotNullWhen(true)] out DecisionProviders<TProvider>? branch)
    {
        branch = null;
        List<ProviderSlot> copies = new(_providers.Count);
        foreach (var instance in _providers)
        {
            try
            {
                if (instance.Fork() is not { } copy)
                {
                    return false;
                }

                copies.Add(copy);
            }
            catch (Exception ex)
            {
                ReportFailure(ex, $"{typeof(TProvider).Name}.Fork");
                return false;
            }
        }

        branch = new DecisionProviders<TProvider>(copies);
        return true;
    }

    public Decision<T> Invoke<TContext, T>(
        TContext context,
        Func<TProvider, TContext, Decision<T>> decide)
        where TContext : IDecisionContext<T>
    {
        foreach (var instance in _providers)
        {
            // A failed factory still blocks a decision if no earlier provider handled it.
            if (instance.FactoryFailed)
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

    /// <summary>Notifies every active provider. Returns false if any factory or notification failed.</summary>
    public bool Notify<TContext, TValue>(
        TContext context,
        TValue value,
        Action<TProvider, TContext, TValue> notify)
    {
        var success = true;
        foreach (var instance in _providers)
        {
            if (instance.FactoryFailed)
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

        public bool FactoryFailed { get; private set; }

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
                    FactoryFailed = true;
                    throw;
                }
            }

            return _provider;
        }

        public ProviderSlot? Fork()
        {
            if (FactoryFailed)
            {
                return null;
            }

            if (_provider == null)
            {
                // A pending factory stays lazy on both paths. A null factory here means it opted out.
                return new ProviderSlot(_factory);
            }

            // Deferring this call would let later decisions on the parent change the snapshot.
            return _provider.Fork() is { } copy ? new ProviderSlot(null, copy) : null;
        }
    }
}
