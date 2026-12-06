using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Utils;

namespace RandomForeseer.Common.Mirrors;

// Identifies the original virtual method whose model-specific overrides are mirrored.
// Keeping the base MethodInfo lets the registry support methods declared below AbstractModel,
// including protected methods excluded by the publicizer.
internal class MirrorMethodSpec
{
    private readonly BindingFlags _lookupFlags;
    private readonly Type[] _parameterTypes;
    private readonly Dictionary<Type, MethodInfo?> _overrideCache = [];

    public string Name { get; }

    public MethodInfo BaseMethod { get; }

    public MirrorMethodSpec(
        Type declaringType,
        string name,
        BindingFlags bindingFlags,
        Type[] parameterTypes)
    {
        Name = name;
        _lookupFlags = bindingFlags | BindingFlags.DeclaredOnly;
        _parameterTypes = parameterTypes;
        BaseMethod = declaringType.GetMethod(name, _lookupFlags, parameterTypes)
                     ?? throw new MissingMethodException(declaringType.FullName, name);
    }

    public static MirrorMethodSpec Hook(string name, Type[] parameterTypes)
    {
        return new MirrorMethodSpec(typeof(AbstractModel), name, ReflectionFlags.PublicInstance, parameterTypes);
    }

    public bool TryGetOverride(Type receiverType, [NotNullWhen(true)] out MethodInfo? overrideMethod)
    {
        if (!_overrideCache.TryGetValue(receiverType, out overrideMethod))
        {
            overrideMethod = FindOverride(receiverType);
            _overrideCache.Add(receiverType, overrideMethod);
        }

        return overrideMethod is not null;
    }

    private MethodInfo? FindOverride(Type receiverType)
    {
        for (var type = receiverType; type != null && type != BaseMethod.DeclaringType; type = type.BaseType)
        {
            var candidate = type.GetMethod(Name, _lookupFlags, _parameterTypes);
            if (candidate?.GetBaseDefinition() == BaseMethod)
            {
                return candidate;
            }
        }

        return null;
    }
}
