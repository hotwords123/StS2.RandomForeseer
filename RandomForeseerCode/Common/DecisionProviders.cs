using RandomForeseer.Api;
using RandomForeseer.Telemetry;

namespace RandomForeseer.Common;

/// <summary>Ordered, prediction-local instances of the factories registered at the start of an attempt.</summary>
internal sealed class DecisionProviders<TProvider> where TProvider : class
{
    private readonly List<Lazy<TProvider?>> _providers;
    private Lazy<TProvider?>? _failedFactory;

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
            // A failed factory blocks later providers. Don't rethrow and log the cached exception
            // on every hit, but still give earlier providers a chance to handle each new request.
            if (instance == _failedFactory)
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
                if (!instance.IsValueCreated)
                {
                    _failedFactory = instance;
                }

                // Provider failures must not trigger a backend retry or a default RNG draw.
                Entry.Logger.Warn($"Decision provider failed for {typeof(TContext).Name}: {ex}");
                ModTelemetry.CaptureException(ex, "prediction_api", typeof(TContext).Name);
                return Decision<T>.Unsupported;
            }
        }

        return Decision<T>.NotHandled;
    }
}
