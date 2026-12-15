using MegaCrit.Sts2.Core.Combat;
using RandomForeseer.Telemetry;
using STS2RitsuLib.Combat.HealthBars;

namespace RandomForeseer.InCombat.UI;

/// <summary>Holds the layouts RitsuLib can capture and lets it clip damage as each hit lands.</summary>
internal sealed class DamagePredictionHealthBarLocks : IDisposable
{
    private readonly List<IDisposable> _handles = [];

    public DamagePredictionHealthBarLocks(CombatState combatState)
    {
        try
        {
            // RitsuLib 0.6.18 only captures visible right-edge bands. Keep every handle it accepts.
            foreach (var creature in combatState.Creatures)
            {
                if (HealthBarForecastLocks.TryLock(creature) is { } handle)
                {
                    _handles.Add(handle);
                }
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        foreach (var handle in _handles)
        {
            // Releasing a lock redraws a Godot control during game action or turn completion.
            try
            {
                handle.Dispose();
            }
            catch (Exception ex)
            {
                Entry.Logger.Warn($"Error releasing a health bar forecast: {ex}");
                ModTelemetry.CaptureException(ex, "combat_prediction_display", "release_health_bar_lock");
            }
        }

        _handles.Clear();
    }
}
