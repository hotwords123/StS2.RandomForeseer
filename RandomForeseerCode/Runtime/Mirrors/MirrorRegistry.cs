using System.Reflection;

namespace RandomForeseer.Runtime.Mirrors;

/// <summary>Defines each virtual method slot once. Scenes hold the typed tables they use.</summary>
internal static class MirrorRegistry
{
    private static readonly HashSet<MethodInfo> DefinedMethods = [];

    public static MethodMirrorRegistry<TDelegate> Define<TDelegate>(
        MethodInfo originalMethod,
        TDelegate baseHandler)
        where TDelegate : Delegate
    {
        var registry = new MethodMirrorRegistry<TDelegate>(originalMethod, baseHandler);
        if (!DefinedMethods.Add(originalMethod))
        {
            throw new InvalidOperationException($"A mirror is already defined for {originalMethod}.");
        }

        return registry;
    }
}
