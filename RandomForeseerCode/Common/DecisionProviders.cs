using RandomForeseer.Api;
using RandomForeseer.Telemetry;

namespace RandomForeseer.Common;

/// <summary>Ordered, prediction-local instances of the factories registered at the start of an attempt.</summary>
internal sealed class DecisionProviders<TProvider> where TProvider : class
{
    private readonly List<Lazy<TProvider?>> _providers;
    private HashSet<Lazy<TProvider?>>? _failedFactories;

    private DecisionProviders(List<Lazy<TProvider?>> providers)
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
        static List<Lazy<TProvider?>> BindAll(List<Func<TState, TProvider?>> factories, TState state) =>
            factories.ConvertAll(factory => new Lazy<TProvider?>(() => factory(state), LazyThreadSafetyMode.None));
    }

    public Decision<T> Invoke<TContext, T>(
        TContext context,
        Func<TProvider, TContext, Decision<T>> decide)
        where TContext : IDecisionContext<T>
    {
        foreach (var instance in _providers)
        {
            // A failed factory still blocks a decision if no earlier provider handled it.
            if (_failedFactories?.Contains(instance) == true)
            {
                return Decision<T>.Unsupported;
            }

            try
            {
                if (instance.Value is not { } provider)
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
                ReportFailure(instance, ex, typeof(TContext).Name);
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
            if (_failedFactories?.Contains(instance) == true)
            {
                success = false;
                continue;
            }

            try
            {
                // An earlier provider may have handled every decision so far.
                if (instance.Value is { } provider)
                {
                    notify(provider, context, value);
                }
            }
            catch (Exception ex)
            {
                ReportFailure(instance, ex, $"{typeof(TContext).Name}.Notify");
                success = false;
            }
        }

        return success;
    }

    private void ReportFailure(Lazy<TProvider?> instance, Exception ex, string operation)
    {
        // Lazy caches factory exceptions. A broadcast can reach multiple failing factories,
        // so remember each one without suppressing later calls to successfully created providers.
        if (!instance.IsValueCreated)
        {
            (_failedFactories ??= []).Add(instance);
        }

        Entry.Logger.Warn($"Decision provider failed for {operation}: {ex}");
        ModTelemetry.CaptureException(ex, "prediction_api", operation);
    }
}
