using System.Reflection;
using RandomForeseer.Utils;

namespace RandomForeseer.Runtime.Mirrors;

/// <summary>Dispatches one virtual method by exact receiver type. Derived types do not inherit registrations.</summary>
/// <remarks>
/// Register handlers on the main thread before the first lookup. The same table caches registered and
/// resolved delegates across predictions, so handlers must not capture prediction models or contexts.
/// </remarks>
internal sealed class MethodMirrorRegistry<TDelegate> where TDelegate : Delegate
{
    private readonly MethodInfo _originalMethod;
    private readonly TDelegate _baseHandler;
    private readonly Dictionary<Type, TDelegate> _invokers = [];

    internal MethodMirrorRegistry(MethodInfo originalMethod, TDelegate baseHandler)
    {
        MirrorSignatureBinder<TDelegate>.Validate(originalMethod);
        _originalMethod = originalMethod;
        _baseHandler = baseHandler;
    }

    /// <summary>Registers a handler whose first parameter is the exact receiver type.</summary>
    /// <remarks>Handlers may request the context by type and select or reorder inputs by their original names.</remarks>
    public void Register<TModel>(Delegate handler) where TModel : class
    {
        var type = typeof(TModel);
        ValidateRegistration(type);
        _invokers.Add(type, MirrorSignatureBinder<TDelegate>.Bind(_originalMethod, type, handler));
    }

    /// <summary>Uses the base behavior without reporting a missing mirror or opening a trace frame.</summary>
    public void RegisterIgnored<TModel>() where TModel : class
    {
        var type = typeof(TModel);
        ValidateRegistration(type);
        _invokers.Add(type, _baseHandler);
    }

    public TDelegate GetInvoker(object receiver)
    {
        var type = receiver.GetType();
        if (_invokers.TryGetValue(type, out var invoker))
        {
            return invoker;
        }

        // Inheriting the original behavior is safe. An unhandled override must report a risk on
        // every call, including cache hits, before continuing with the same base behavior.
        var implementation = FindOverride(type);
        invoker = implementation == null
            ? _baseHandler
            : MirrorSignatureBinder<TDelegate>.BindUnsupported(_originalMethod, implementation, _baseHandler);
        _invokers.Add(type, invoker);
        return invoker;
    }

    private void ValidateRegistration(Type type)
    {
        if (!_originalMethod.DeclaringType!.IsAssignableFrom(type))
        {
            throw new ArgumentException($"{type} is not a valid receiver for {_originalMethod}.");
        }

        if (_invokers.ContainsKey(type))
        {
            throw new InvalidOperationException($"{type} already has a mirror registration.");
        }
    }

    private MethodInfo? FindOverride(Type receiverType)
    {
        // A method hidden with 'new' does not override the original slot.
        for (var type = receiverType; type != null && type != _originalMethod.DeclaringType; type = type.BaseType)
        {
            foreach (var method in type.GetMethods(ReflectionFlags.AllInstance | BindingFlags.DeclaredOnly))
            {
                if (method.IsVirtual && method.GetBaseDefinition() == _originalMethod)
                {
                    return method;
                }
            }
        }

        return null;
    }
}
