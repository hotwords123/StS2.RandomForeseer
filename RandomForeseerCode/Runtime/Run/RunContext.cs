using System.Reflection;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;

namespace RandomForeseer.Runtime.Run;

/// <summary>Owns the run graph for one out-of-combat prediction.</summary>
/// <remarks>
/// All players in the run share this context. Resolve each original player with
/// <see cref="RuntimeContext.GetClone{T}"/> to use that player's current prediction state.
/// </remarks>
internal sealed class RunContext : RuntimeContext
{
    public override IRunState RunState { get; }

    public RunContext(IRunState source)
    {
        ArgumentNullException.ThrowIfNull(source);

        RunState = Copy(source, "$run");
    }

    protected override void RecordRiskCore(
        PredictionRiskReason reason,
        PredictionTraceFrame? trace,
        MethodInfo? method,
        string? detail)
    {
    }
}
