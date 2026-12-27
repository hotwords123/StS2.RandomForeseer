using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph.Plans;

/// <summary>Emits field access for one bound plan; recursive policy decisions remain in the active copier.</summary>
/// <remarks>Field accesses, names and recursive call targets are embedded in the generated IL.</remarks>
internal static class GraphExecutionCompiler
{
    // Match CopyChildOrDefault<T>(T, string).
    private static readonly MethodInfo CopyChildOrDefaultMethod = typeof(PredictionGraphCopier).GetMethod(
        nameof(PredictionGraphCopier.CopyChildOrDefault),
        genericParameterCount: 1,
        types: [Type.MakeGenericMethodParameter(0), typeof(string)])!;

    private static readonly MethodInfo CopyOwnedMethod = typeof(PredictionGraphCopier).GetMethod(
        nameof(PredictionGraphCopier.CopyOwned),
        BindingFlags.Instance | BindingFlags.NonPublic)!;

    /// <summary>Fills a shallow copy, including an existing boxed value.</summary>
    internal delegate void ObjectPopulator(object source, object clone, PredictionGraphCopier copier);

    /// <summary>Copies inline value storage through a typed local and returns the populated value.</summary>
    internal delegate T ValueCopier<T>(T source, PredictionGraphCopier copier);

    /// <summary>Compiles field writes to an object or box whose runtime type matches the plan.</summary>
    internal static ObjectPopulator CompileObject(GraphTypePlan plan)
    {
        var method = new DynamicMethod(
            $"GraphPopulate_{plan.Type.Name}",
            typeof(void),
            [typeof(object), typeof(object), typeof(PredictionGraphCopier)],
            typeof(GraphExecutionCompiler).Module,
            skipVisibility: true);
        var il = method.GetILGenerator();

        // unbox yields a managed pointer into the copied box, so stfld updates that same identity.
        var storageType = plan.Type.IsValueType ? plan.Type.MakeByRefType() : plan.Type;
        var source = il.DeclareLocal(storageType);
        var clone = il.DeclareLocal(storageType);

        il.Emit(OpCodes.Ldarg_0);
        il.Emit(plan.Type.IsValueType ? OpCodes.Unbox : OpCodes.Castclass, plan.Type);
        il.Emit(OpCodes.Stloc, source);

        il.Emit(OpCodes.Ldarg_1);
        il.Emit(plan.Type.IsValueType ? OpCodes.Unbox : OpCodes.Castclass, plan.Type);
        il.Emit(OpCodes.Stloc, clone);

        EmitFields(
            il,
            plan.Fields,
            () => il.Emit(OpCodes.Ldloc, source),
            () => il.Emit(OpCodes.Ldloc, clone),
            copierArgument: 2);
        il.Emit(OpCodes.Ret);

        return method.CreateDelegate<ObjectPopulator>();
    }

    /// <summary>Compiles copying for a non-nullable value type, retaining untouched fields from the source.</summary>
    internal static ValueCopier<T> CompileValue<T>(GraphTypePlan<T> plan)
    {
        var method = new DynamicMethod(
            $"GraphCopyValue_{typeof(T).Name}",
            typeof(T),
            [typeof(T), typeof(PredictionGraphCopier)],
            typeof(GraphExecutionCompiler).Module,
            skipVisibility: true);
        var il = method.GetILGenerator();

        // Start with the whole value; field writes target the local through ldloca.
        var clone = il.DeclareLocal(typeof(T));
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Stloc, clone);

        EmitFields(
            il,
            plan.Fields,
            () => il.Emit(OpCodes.Ldarga_S, (byte)0),
            () => il.Emit(OpCodes.Ldloca, clone),
            copierArgument: 1);

        il.Emit(OpCodes.Ldloc, clone);
        il.Emit(OpCodes.Ret);

        return method.CreateDelegate<ValueCopier<T>>();
    }

    /// <summary>Emits Reset or typed recursive Copy for each field requiring a write.</summary>
    /// <param name="il">The dynamic method's instruction stream.</param>
    /// <param name="fields">Field descriptions consumed during code generation.</param>
    /// <param name="loadSource">Emits an object reference or managed pointer for reading the source field.</param>
    /// <param name="loadClone">Emits an object reference or managed pointer for writing the destination field.</param>
    /// <param name="copierArgument">The copier's zero-based IL argument index.</param>
    private static void EmitFields(
        ILGenerator il,
        IReadOnlyList<GraphFieldPlan> fields,
        Action loadSource,
        Action loadClone,
        short copierArgument)
    {
        foreach (var plan in fields)
        {
            var field = plan.Field;
            var value = il.DeclareLocal(field.FieldType);
            var nextField = il.DefineLabel();

            // C# represents volatile with a required modifier; IL uses a prefix on each field access.
            var isVolatile = field.GetRequiredCustomModifiers().Contains(typeof(IsVolatile));

            if (plan.Action == GraphFieldAction.Reset)
            {
                // initobj produces default(TField) for both reference and value fields.
                il.Emit(OpCodes.Ldloca, value);
                il.Emit(OpCodes.Initobj, field.FieldType);
            }
            else
            {
                loadSource();
                if (isVolatile)
                {
                    il.Emit(OpCodes.Volatile);
                }

                il.Emit(OpCodes.Ldfld, field);
                il.Emit(OpCodes.Stloc, value);

                // The shallow copy already contains null. Preserve both accesses for volatile fields.
                if (!field.FieldType.IsValueType && !isVolatile)
                {
                    il.Emit(OpCodes.Ldloc, value);
                    il.Emit(OpCodes.Brfalse, nextField);
                }
            }

            // Keep the destination below the value-producing instructions for the final stfld.
            loadClone();
            if (plan.Action == GraphFieldAction.Reset)
            {
                il.Emit(OpCodes.Ldloc, value);
            }
            else
            {
                var method = plan.Action == GraphFieldAction.CopyOwned
                    ? CopyOwnedMethod
                    : CopyChildOrDefaultMethod;
                il.Emit(OpCodes.Ldarg, copierArgument);
                il.Emit(OpCodes.Ldloc, value);
                il.Emit(OpCodes.Ldstr, field.Name);
                il.Emit(OpCodes.Call, method.MakeGenericMethod(field.FieldType));
            }

            if (isVolatile)
            {
                il.Emit(OpCodes.Volatile);
            }

            // Direct IL with skipVisibility also fills private inherited and readonly instance fields.
            il.Emit(OpCodes.Stfld, field);
            il.MarkLabel(nextField);
        }
    }
}
