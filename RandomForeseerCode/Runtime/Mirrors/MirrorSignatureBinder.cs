using System.Linq.Expressions;
using System.Reflection;
using RandomForeseer.Common;

namespace RandomForeseer.Runtime.Mirrors;

/// <summary>Binds a model handler and its trace scope into a single typed delegate.</summary>
/// <remarks>
/// The synchronous signature starts with the original receiver and a RuntimeContext. Match parameters
/// by original name, exact type and <c>ref/out/in</c> mode. Both the synchronous delegate and the
/// handler must preserve every <c>out</c> parameter. Unused inputs and <c>ref</c> parameters may be omitted.
/// Result types must match exactly.
/// A vanilla Task represents a synchronous void action in prediction.
/// </remarks>
internal static class MirrorSignatureBinder<TDelegate> where TDelegate : Delegate
{
    private static readonly MethodInfo Invoke = typeof(TDelegate).GetMethod(nameof(Action.Invoke))!;
    private static readonly ParameterInfo[] Parameters = Invoke.GetParameters();

    public static void Validate(MethodInfo originalMethod)
    {
        if (originalMethod.IsStatic || !originalMethod.IsVirtual ||
            originalMethod.GetBaseDefinition() != originalMethod)
        {
            throw new ArgumentException(
                "Define the mirror at the original virtual method slot.",
                nameof(originalMethod));
        }

        var inputs = originalMethod.GetParameters();
        var result = originalMethod.ReturnType == typeof(Task) ? typeof(void) : originalMethod.ReturnType;
        if (originalMethod.ContainsGenericParameters || originalMethod.DeclaringType!.IsValueType ||
            !IsSupportedType(result) || typeof(Task).IsAssignableFrom(result) ||
            inputs.Any(parameter => !IsSupportedParameter(parameter)))
        {
            throw new ArgumentException($"Unsupported mirror signature for {originalMethod}.");
        }

        if (Parameters is not [var receiver, var context, ..] ||
            receiver.ParameterType != originalMethod.DeclaringType ||
            !typeof(RuntimeContext).IsAssignableFrom(context.ParameterType))
        {
            throw new ArgumentException("The synchronous signature must start with the receiver and runtime context.");
        }

        RequireOutputs(inputs, Parameters.Skip(2));
        foreach (var parameter in Parameters.Skip(2))
        {
            var input = inputs.SingleOrDefault(candidate => candidate.Name == parameter.Name);
            if (input == null || !ParametersMatch(input, parameter))
            {
                throw new ArgumentException($"Synchronous argument {parameter.Name} does not match {originalMethod}.");
            }
        }

        if (Invoke.ReturnType != result)
        {
            throw new ArgumentException($"Synchronous result must be {result} for {originalMethod}.");
        }
    }

    private static bool IsSupportedType(Type type) =>
        !type.IsByRef && !type.IsByRefLike && !type.IsPointer && !type.IsFunctionPointer;

    private static bool IsSupportedParameter(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        return IsSupportedType(type.IsByRef ? type.GetElementType()! : type);
    }

    private static bool ParametersMatch(ParameterInfo left, ParameterInfo right) =>
        left.ParameterType == right.ParameterType &&
        (!left.ParameterType.IsByRef || left.IsIn == right.IsIn && left.IsOut == right.IsOut);

    private static bool IsOutParameter(ParameterInfo parameter) => parameter.ParameterType.IsByRef && parameter.IsOut;

    private static void RequireOutputs(IEnumerable<ParameterInfo> source, IEnumerable<ParameterInfo> target)
    {
        foreach (var output in source.Where(IsOutParameter))
        {
            if (!target.Any(parameter => parameter.Name == output.Name && IsOutParameter(parameter)))
            {
                throw new ArgumentException($"Mirror must bind out parameter {output.Name}.");
            }
        }
    }

    public static TDelegate Bind(MethodInfo originalMethod, Type receiverType, Delegate handler)
    {
        // Func and Action use placeholder argument names. Read names from the bound method and
        // verify its signature matches the delegate before using those names for argument selection.
        var inputs = handler.Method.GetParameters();
        var handlerInvoke = handler.GetType().GetMethod(nameof(Action.Invoke))!;
        var invokeParameters = handlerInvoke.GetParameters();
        if (handler.GetInvocationList().Length != 1 ||
            inputs.Length != invokeParameters.Length ||
            !inputs.Zip(invokeParameters).All(pair => ParametersMatch(pair.First, pair.Second)))
        {
            throw new ArgumentException("Mirror handlers require a single normally bound method.", nameof(handler));
        }

        if (inputs.Length == 0 || inputs[0].ParameterType != receiverType)
        {
            throw new ArgumentException("The handler must start with its registered receiver type.", nameof(handler));
        }

        if (handler.Method.ReturnType != Invoke.ReturnType || handlerInvoke.ReturnType != Invoke.ReturnType)
        {
            throw new ArgumentException($"Handler must return {Invoke.ReturnType}.", nameof(handler));
        }

        RequireOutputs(Parameters.Skip(2), inputs.Skip(1));
        var parameters = CreateParameters();
        var arguments = new List<Expression> { Expression.Convert(parameters[0], receiverType) };
        foreach (var input in inputs.Skip(1))
        {
            if (typeof(RuntimeContext).IsAssignableFrom(input.ParameterType))
            {
                if (!input.ParameterType.IsAssignableFrom(parameters[1].Type))
                {
                    throw new ArgumentException($"Incompatible injected context: {input}.");
                }

                arguments.Add(parameters[1]);
                continue;
            }

            // The synchronous signature may omit inputs that are only available in live gameplay.
            // ParameterExpression.Type exposes the element type for a by-ref argument.
            var source = Parameters.Skip(2).SingleOrDefault(parameter => parameter.Name == input.Name);
            if (source == null || !ParametersMatch(source, input))
            {
                throw new ArgumentException($"Handler parameter {input} does not match an input of {originalMethod}.");
            }

            arguments.Add(parameters[source.Position]);
        }

        // Both Bind and BindUnsupported forward by-ref arguments directly. Copying through locals would break
        // aliasing and could lose writes made before an exception.
        var call = Expression.Invoke(Expression.Constant(handler), arguments);
        return Compile(originalMethod, parameters, call);
    }

    public static TDelegate BindUnsupported(
        MethodInfo originalMethod,
        MethodInfo implementation,
        TDelegate baseHandler)
    {
        var parameters = CreateParameters();
        var risk = Expression.Call(
            parameters[1],
            nameof(RuntimeContext.RecordRisk),
            null,
            Expression.Constant(PredictionRiskReason.MethodNotMirrored),
            Expression.Constant(originalMethod, typeof(MethodInfo)),
            Expression.Constant($"Unsupported Runtime mirror: {implementation}."));
        var fallback = Expression.Invoke(Expression.Constant(baseHandler), parameters);
        return Compile(originalMethod, parameters, Expression.Block(risk, fallback));
    }

    private static ParameterExpression[] CreateParameters() => Parameters
        .Select(parameter => Expression.Parameter(parameter.ParameterType, parameter.Name))
        .ToArray();

    private static TDelegate Compile(MethodInfo originalMethod, ParameterExpression[] parameters, Expression body)
    {
        // Restore the enclosing trace even when risk reporting or the handler throws.
        var scope = Expression.Variable(typeof(IDisposable), "scope");
        var begin = Expression.Call(
            parameters[1],
            nameof(RuntimeContext.BeginMirrorInvocation),
            null,
            parameters[0],
            Expression.Constant(originalMethod, typeof(MethodInfo)));
        var dispose = Expression.IfThen(
            Expression.ReferenceNotEqual(scope, Expression.Constant(null, typeof(IDisposable))),
            Expression.Call(scope, nameof(IDisposable.Dispose), null));
        var invocation = Expression.Block(
            [scope],
            Expression.Assign(scope, begin),
            Expression.TryFinally(body, dispose));

        return Expression.Lambda<TDelegate>(invocation, parameters).Compile();
    }
}
