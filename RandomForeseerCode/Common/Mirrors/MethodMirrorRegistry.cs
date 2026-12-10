using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using MegaCrit.Sts2.Core.Modding;

namespace RandomForeseer.Common.Mirrors;

/// <summary>
/// Describes the dispatch policy selected for one mirrored virtual method.
/// </summary>
internal enum MirrorDispatchKind
{
    /// <summary>The runtime type inherits the base implementation and needs no mirror handler.</summary>
    NotOverridden,

    /// <summary>The runtime type has a registered prediction handler.</summary>
    Handled,

    /// <summary>The runtime type has an unregistered override with a best-effort inferred prediction handler.</summary>
    Inferred,

    /// <summary>The override was reviewed and intentionally has no prediction-relevant behavior.</summary>
    Ignored,

    /// <summary>The override is gameplay-relevant but has no safe prediction handler.</summary>
    Unsupported
}

internal readonly record struct MirrorDispatchResult(MirrorDispatchKind Kind);

internal readonly record struct MirrorDispatchResult<TResult>(MirrorDispatchKind Kind, TResult Value);

/// <summary>
/// Analyzes one unregistered virtual action override and, when structurally supported, creates its inferred handler.
/// </summary>
/// <remarks>
/// Inference is performed once per exact runtime type and must depend only on type-level method structure. The returned
/// handler may resolve instance-dependent values or skip inapplicable candidates, but it must not capture a receiver or
/// context instance. The registry owns incomplete-risk recording for inferred invocations.
/// </remarks>
internal delegate Action<TBase, TContext>? MethodMirrorInferrer<in TBase, in TContext>(
    Type runtimeType,
    MethodInfo overrideMethod)
    where TBase : class
    where TContext : IMethodMirrorContext<TBase>;

internal sealed class MirrorRegistrations<TRegistration>(MirrorMethodSpec method)
{
    private readonly Dictionary<Type, TRegistration> _entries = [];

    public void Add(Type type, TRegistration registration)
    {
        if (!method.TryGetOverride(type, out _))
        {
            throw new InvalidOperationException(
                $"{type.FullName} does not override {method.BaseMethod.DeclaringType?.FullName}.{method.Name}.");
        }

        _entries.Add(type, registration);
    }

    public bool TryGetRegistration(Type type, [MaybeNullWhen(false)] out TRegistration registration)
    {
        if (_entries.TryGetValue(type, out registration))
        {
            return true;
        }

        return method.TryGetOverride(type, out var implementation) &&
            implementation.DeclaringType is { } declaringType &&
            declaringType != type &&
            _entries.TryGetValue(declaringType, out registration);
    }
}

/// <summary>
/// Dispatches one mirrored virtual action method against the exact runtime type of one receiver.
/// </summary>
/// <remarks>
/// Invocation-wide behavior such as listener enumeration and hook ordering belongs to the facade layered over this
/// registry. All registrations must finish before the first query or invocation because lookup results are cached.
/// </remarks>
internal sealed class MethodMirrorRegistry<TBase, TContext>(MirrorMethodSpec method)
    where TBase : class
    where TContext : IMethodMirrorContext<TBase>
{
    // All registrations must be completed before the first invocation. Registries are built during
    // static initialization and do not support runtime registration.
    private readonly MirrorRegistrations<LookupResult> _registrations = new(method);
    private readonly Dictionary<Type, LookupResult> _lookupCache = [];

    private MethodMirrorInferrer<TBase, TContext>? _inferrer;
    private bool _allowInference = true;

    /// <summary>
    /// Gets or sets whether unregistered gameplay overrides may use the registered Type-level inferrer.
    /// </summary>
    /// <remarks>
    /// Changing this policy clears only resolved Type lookups. Explicit handled and ignored registrations remain
    /// intact, and the registered inferrer remains available if inference is enabled again.
    /// </remarks>
    public bool AllowInference
    {
        get => _allowInference;
        set
        {
            if (_allowInference != value)
            {
                _allowInference = value;
                InvalidateLookupCache();
            }
        }
    }

    /// <summary>
    /// Invalidates all resolved exact-runtime-type lookups while preserving explicit registrations.
    /// </summary>
    public void InvalidateLookupCache()
    {
        _lookupCache.Clear();
    }

    public void Register<TModel>(Action<TModel, TContext> handler)
        where TModel : TBase
    {
        _registrations.Add(typeof(TModel), new LookupResult(
            MirrorDispatchKind.Handled,
            (receiver, context) => handler((TModel)receiver, context)));
    }

    public void RegisterIgnored<TModel>()
        where TModel : TBase
    {
        _registrations.Add(typeof(TModel), new LookupResult(MirrorDispatchKind.Ignored, null));
    }

    /// <summary>
    /// Registers the single type-level fallback used to infer unregistered, gameplay-relevant overrides.
    /// </summary>
    public void RegisterInferrer(MethodMirrorInferrer<TBase, TContext> inferrer)
    {
        ArgumentNullException.ThrowIfNull(inferrer);

        _inferrer = _inferrer is not null
            ? throw new InvalidOperationException($"Mirror for {method.Name} already has a registered inferrer.")
            : inferrer;
    }

    /// <summary>
    /// Returns whether an explicitly registered handler applies to the receiver.
    /// </summary>
    public bool HasRegisteredHandler(TBase receiver)
    {
        return _registrations.TryGetRegistration(receiver.GetType(), out var result) &&
               result.Kind is MirrorDispatchKind.Handled;
    }

    /// <summary>Returns whether the receiver has an explicit or inferred handler.</summary>
    public bool HasExecutableHandler(TBase receiver)
    {
        return Lookup(receiver.GetType()).Kind is MirrorDispatchKind.Handled or MirrorDispatchKind.Inferred;
    }

    /// <summary>
    /// Invokes only an explicit registration for the receiver or its override, without resolving inference or unsupported fallbacks.
    /// </summary>
    /// <remarks>
    /// Selective hook mirrors use this to replace the few listeners that need prediction state while allowing their
    /// facade to call every other listener's original read-only implementation without recording mirror risk.
    /// </remarks>
    public bool TryInvokeRegistered(
        TBase receiver,
        TContext context,
        out MirrorDispatchResult dispatchResult)
    {
        if (!_registrations.TryGetRegistration(receiver.GetType(), out var result))
        {
            dispatchResult = default;
            return false;
        }

        if (result.Kind is MirrorDispatchKind.Handled)
        {
            using (context.PushDispatchSource(receiver, method))
            {
                result.Handler!(receiver, context);
            }
        }

        dispatchResult = new MirrorDispatchResult(result.Kind);
        return true;
    }

    public MirrorDispatchResult Invoke(TBase receiver, TContext context)
    {
        var (kind, handler) = Lookup(receiver.GetType());
        if (kind is MirrorDispatchKind.NotOverridden or MirrorDispatchKind.Ignored)
        {
            return new MirrorDispatchResult(kind);
        }

        using (context.PushDispatchSource(receiver, method))
        {
            switch (kind)
            {
                case MirrorDispatchKind.Handled:
                    handler!(receiver, context);
                    break;

                case MirrorDispatchKind.Inferred:
                    // Inferred mirrors are always incomplete by definition. Record the risk before invoking the handler.
                    context.RecordMethodMirrorIncompleteRisk();
                    handler!(receiver, context);
                    break;

                case MirrorDispatchKind.Unsupported:
                    context.RecordMethodNotMirroredRisk();
                    break;

                default:
                    throw new InvalidOperationException($"Unexpected mirror dispatch kind {kind}.");
            }

            return new MirrorDispatchResult(kind);
        }
    }

    private LookupResult Lookup(Type type)
    {
        if (_lookupCache.TryGetValue(type, out var result) ||
            _registrations.TryGetRegistration(type, out result))
        {
            return result;
        }

        if (!method.TryGetOverride(type, out var overrideMethod))
        {
            result = new LookupResult(MirrorDispatchKind.NotOverridden, null);
        }
        else if (TryGetMod(overrideMethod, out var mod) && mod.manifest?.affectsGameplay is false)
        {
            Entry.Logger.Info(
                $"Mirror for {method.Name} ignored unsupported {type.FullName} from non-gameplay mod {mod.manifest?.id}.");
            result = new LookupResult(MirrorDispatchKind.Ignored, null);
        }
        else if (_allowInference && _inferrer?.Invoke(type, overrideMethod) is { } inferredHandler)
        {
            Entry.Logger.Info(
                $"Mirror for {method.Name} will best-effort infer behavior for unregistered {type.FullName}.");
            result = new LookupResult(MirrorDispatchKind.Inferred, inferredHandler);
        }
        else
        {
            Entry.Logger.Info(
                $"No mirror is registered for {method.Name} on {type.FullName}; preview results may be incomplete.");
            result = new LookupResult(MirrorDispatchKind.Unsupported, null);
        }

        _lookupCache.Add(type, result);
        return result;
    }

    private static bool TryGetMod(MethodInfo overrideMethod, [NotNullWhen(true)] out Mod? mod)
    {
        var declaringType = overrideMethod.DeclaringType;
        if (declaringType is null)
        {
            mod = null;
            return false;
        }

        // StS2 v0.109.0 centralizes base-game, mod, and test mock type lookup here.
        mod = AssemblyInfo.ModForType(declaringType, out var isBaseGame);
        return !isBaseGame && mod is not null;
    }

    private readonly record struct LookupResult(
        MirrorDispatchKind Kind,
        Action<TBase, TContext>? Handler);
}

/// <summary>
/// Dispatches one mirrored virtual result method and falls back to a caller-provided value when no result is available.
/// </summary>
/// <remarks>
/// This result-producing counterpart is used by methods that return a value. Registrations must finish
/// before the first invocation because exact-type lookup results are cached.
/// </remarks>
internal sealed class MethodMirrorRegistry<TBase, TContext, TResult>(MirrorMethodSpec method)
    where TBase : class
    where TContext : IMethodMirrorContext<TBase>
{
    // All registrations must be completed before the first invocation. Registries are built during
    // static initialization and do not support runtime registration.
    private readonly MirrorRegistrations<LookupResult> _registrations = new(method);
    private readonly Dictionary<Type, LookupResult> _lookupCache = [];

    public void Register<TModel>(Func<TModel, TContext, TResult> handler)
        where TModel : TBase
    {
        _registrations.Add(typeof(TModel), new LookupResult(
            MirrorDispatchKind.Handled,
            (receiver, context) => handler((TModel)receiver, context)));
    }

    /// <summary>
    /// Invokes only an explicit registration for the receiver or its override, without resolving unsupported fallbacks.
    /// </summary>
    /// <remarks>
    /// The caller owns the strongly typed original-method fallback when this returns <see langword="false"/>.
    /// This path records no prediction risk.
    /// </remarks>
    public bool TryInvokeRegistered(
        TBase receiver,
        TContext context,
        out MirrorDispatchResult<TResult> dispatchResult)
    {
        if (!_registrations.TryGetRegistration(receiver.GetType(), out var registration))
        {
            dispatchResult = default;
            return false;
        }

        using (context.PushDispatchSource(receiver, method))
        {
            dispatchResult = new MirrorDispatchResult<TResult>(
                registration.Kind,
                registration.Handler!(receiver, context));
        }

        return true;
    }

    public MirrorDispatchResult<TResult> Invoke(
        TBase receiver,
        TContext context,
        TResult defaultResult)
    {
        var (kind, handler) = Lookup(receiver.GetType());
        if (kind is MirrorDispatchKind.NotOverridden or MirrorDispatchKind.Ignored)
        {
            return new MirrorDispatchResult<TResult>(kind, defaultResult);
        }

        using (context.PushDispatchSource(receiver, method))
        {
            if (kind is MirrorDispatchKind.Handled)
            {
                return new MirrorDispatchResult<TResult>(kind, handler!(receiver, context));
            }

            context.RecordMethodNotMirroredRisk();
            return new MirrorDispatchResult<TResult>(kind, defaultResult);
        }
    }

    private LookupResult Lookup(Type type)
    {
        if (_lookupCache.TryGetValue(type, out var result) ||
            _registrations.TryGetRegistration(type, out result))
        {
            return result;
        }

        if (!method.TryGetOverride(type, out _))
        {
            result = new LookupResult(MirrorDispatchKind.NotOverridden, null);
        }
        else
        {
            Entry.Logger.Info(
                $"No mirror is registered for {method.Name} on {type.FullName}; preview results may be incomplete.");
            result = new LookupResult(MirrorDispatchKind.Unsupported, null);
        }

        _lookupCache.Add(type, result);
        return result;
    }

    private readonly record struct LookupResult(
        MirrorDispatchKind Kind,
        Func<TBase, TContext, TResult>? Handler);
}
