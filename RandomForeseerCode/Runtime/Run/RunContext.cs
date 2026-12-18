using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Merchant;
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

    /// <summary>Copies the original merchant inventory into the same graph as its player.</summary>
    /// <remarks>
    /// The merchant synchronizer owns the inventory outside the run graph. Supply it before the first
    /// inventory operation, then resolve individual source entries with <see cref="RuntimeContext.GetClone{T}"/>.
    /// </remarks>
    public MerchantInventory CopyMerchantInventory(MerchantInventory source)
    {
        ArgumentNullException.ThrowIfNull(source);

        // Require an existing player mapping before a new root can pull in an unrelated run.
        _ = GetClone(source.Player);
        return Copy(source, "$merchantInventory");
    }

    protected override void RecordRiskCore(
        PredictionRiskReason reason,
        PredictionTraceFrame? trace,
        MethodInfo? method,
        string? detail)
    {
    }
}
