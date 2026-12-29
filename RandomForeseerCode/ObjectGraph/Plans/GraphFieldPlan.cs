using System.Reflection;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph.Plans;

/// <summary>Describes a field write for IL generation: its metadata and bound operation.</summary>
internal sealed class GraphFieldPlan(FieldInfo field, MethodInfo? copyMethod)
{
    private static readonly MethodInfo CopyChildOrDefaultMethod = typeof(PredictionGraphCopier).GetMethod(
        nameof(PredictionGraphCopier.CopyChildOrDefault),
        genericParameterCount: 1,
        types: [Type.MakeGenericMethodParameter(0), typeof(string)])!;

    private static readonly MethodInfo CopyOwnedMethod = typeof(PredictionGraphCopier).GetMethod(
        nameof(PredictionGraphCopier.CopyOwned),
        BindingFlags.Instance | BindingFlags.NonPublic)!;

    public FieldInfo Field { get; } = field;

    /// <summary>A direct call taking the copier, source value and field name. Null resets the field.</summary>
    public MethodInfo? CopyMethod { get; } = copyMethod;

    /// <summary>Returns no plan when the shallow copy already holds the desired value.</summary>
    public static GraphFieldPlan? Bind(FieldInfo field, GraphCopyPolicy policy)
    {
        var action = policy.GetFieldRule(field).Strategy;
        if (action == GraphFieldAction.Keep)
        {
            return null;
        }

        if (action == GraphFieldAction.Reset)
        {
            return new GraphFieldPlan(field, null);
        }

        var storage = policy.GetPlan(field.FieldType);
        if (storage.UseShallowCopy)
        {
            return null;
        }

        var method = action switch
        {
            GraphFieldAction.Copy => CopyChildOrDefaultMethod.MakeGenericMethod(field.FieldType),
            GraphFieldAction.CopyOwned => storage.OwnedCopyMethod ?? CopyOwnedMethod.MakeGenericMethod(field.FieldType),
            _ => throw new InvalidOperationException($"Invalid field rule {action} for {field}.")
        };

        return new GraphFieldPlan(field, method);
    }
}

