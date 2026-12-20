using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Returns completed predictions, including those with recorded risks. Only failures trigger fallback.</summary>
internal static class RunPrediction
{
    /// <remarks>
    /// Materialize the result inside <paramref name="predict"/> and keep intermediate results local.
    /// On failure the caller can run the existing prediction from the original inputs after disposal.
    /// </remarks>
    public static bool TryWithRuntime<TResult>(
        IRunState source,
        string subsystem,
        string operation,
        Func<RunContext, TResult> predict,
        [MaybeNullWhen(false)] out TResult result)
        where TResult : notnull
    {
        try
        {
            using var context = new RunContext(source);
            result = predict(context);
            return true;
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Runtime {subsystem}/{operation} failed. Falling back to original: {ex}");
            ModTelemetry.CaptureException(ex, subsystem, operation);
        }

        result = default;
        return false;
    }
}
