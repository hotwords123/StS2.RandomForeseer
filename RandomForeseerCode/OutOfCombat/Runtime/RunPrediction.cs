using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Returns completed predictions, including those with recorded risks. Unsupported requests and failures return false.</summary>
internal static class RunPrediction
{
    /// <remarks>
    /// <paramref name="canPredict"/> runs before copying the run so registry initialization failures
    /// share the same fallback path as simulation failures.
    /// Materialize the result inside <paramref name="predict"/> and keep intermediate results local.
    /// On failure the caller can run the existing prediction from the original inputs after disposal.
    /// </remarks>
    public static bool TryWithRuntime<TResult>(
        IRunState source,
        string subsystem,
        string operation,
        Func<RunContext, TResult> predict,
        [MaybeNullWhen(false)] out TResult result,
        Func<bool>? canPredict = null)
        where TResult : notnull
    {
        try
        {
            if (canPredict?.Invoke() == false)
            {
                result = default;
                return false;
            }

            var netGameType = RunManager.Instance.GetCurrentNetGameType();
            var settings = ModData.Settings;
            using var context = new RunContext(source)
            {
                NetGameType = netGameType,
                FairModeEnabled = settings.FairModeEnabled
            };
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
