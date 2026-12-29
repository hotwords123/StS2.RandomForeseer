using System.Reflection;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.ObjectGraph;

namespace RandomForeseer.Runtime;

/// <summary>Owns the graph copier, identity mappings and source trace for one synchronous prediction.</summary>
/// <remarks>
/// Keep the source graph stable for as long as the prediction may need additional roots.
/// Materialize results before disposal. Results may retain copied models after the mappings are cleared.
/// If copying or execution fails, discard the context and all partial results. Retry from the original inputs.
/// </remarks>
internal abstract class RuntimeContext(RuntimeGraphContext graphContext) : IDisposable
{
    private readonly PredictionGraphCopier _copier =
        new(new PredictionObjectScope(), RuntimeGraphPolicy.Instance, graphContext);
    private readonly PredictionTrace _trace = new();

    /// <summary>The run reachable from the captured scene, including its prediction-local RNG streams.</summary>
    public abstract IRunState RunState { get; }

    public PredictionTraceFrame? CurrentFrame => _trace.Current;

    /// <summary>Copies a source root into this prediction, preserving changes to existing copies.</summary>
    /// <remarks>
    /// A scene may defer a root until its first read or write. Pass the original object so references
    /// shared with earlier roots resolve to the same prediction-local instances.
    /// </remarks>
    protected T Copy<T>(T source, string path) => _copier.Copy(source, path);

    /// <summary>Looks up an already registered copy without adding a new root.</summary>
    public T GetClone<T>(T source) where T : class => _copier.Scope.GetClone(source);

    /// <summary>Scopes a prediction action that has no single mirrored method.</summary>
    public IDisposable BeginAction(AbstractModel source, PredictionActionKind action) =>
        _trace.Push(source, PredictionInvocation.ForAction(action));

    public IDisposable? BeginMirrorInvocation(object? receiver, MethodInfo originalMethod) =>
        receiver is AbstractModel model
            ? _trace.Push(model, PredictionInvocation.ForMethod(originalMethod))
            : null;

    public void RecordRisk(PredictionRiskReason reason, MethodInfo? method, string? detail = null)
    {
        var trace = CurrentFrame;
        RecordRiskCore(reason, trace, method ?? trace?.Invocation.Method, detail);
    }

    protected abstract void RecordRiskCore(
        PredictionRiskReason reason,
        PredictionTraceFrame? trace,
        MethodInfo? method,
        string? detail);

    /// <summary>Records the missing behavior and returns the exception for the caller to throw.</summary>
    public RuntimePredictionUnsupportedException Unsupported(string reason)
    {
        RecordRisk(PredictionRiskReason.MethodNotMirrored, null, reason);
        return new RuntimePredictionUnsupportedException(reason);
    }

    public void Dispose() => _copier.Scope.Dispose();
}
