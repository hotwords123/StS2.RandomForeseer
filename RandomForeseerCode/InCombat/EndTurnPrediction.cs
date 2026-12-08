using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Players;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Telemetry;

namespace RandomForeseer.InCombat;

internal static class EndTurnPrediction
{
    public static CombatPredictionProjection? Predict(CombatState combatState)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.EndTurnPredictionEnabled ||
            LocalContext.GetMe(combatState) is not { } player)
        {
            return null;
        }

        try
        {
            using var session = new CombatPredictionSession(combatState, settings);
            var simulator = session.Simulator;
            Simulate(simulator, player);
            return CombatPredictionProjector.Project(simulator.History, rootFrame: null, playerFilter: player);
        }
        catch (Exception ex)
        {
            Entry.Logger.Error($"End-turn prediction failed: {ex}");
            ModTelemetry.CaptureException(ex, "end_turn_prediction", "predict");
            return null;
        }
    }

    /// <summary>Continues a completed action on the same simulator and appends its turn-end damage.</summary>
    public static DamageProjection? ContinueAfterAction(CombatPredictionSimulator simulator)
    {
        var settings = ModData.Settings;
        if (!settings.EndTurnPredictionEnabled || !settings.CombatDamagePredictionEnabled ||
            LocalContext.GetMe(simulator.State.CombatState) is not { } player ||
            simulator.IsOverOrEnding)
        {
            return null;
        }

        var startIndex = simulator.History.Entries.Count;
        Simulate(simulator, player);
        return CombatPredictionProjector.ProjectTurnEndDamage(simulator.History, startIndex);
    }

    private static void Simulate(CombatPredictionSimulator simulator, Player player)
    {
        simulator.SimulateEndPlayerTurn();
        if (ModData.Settings.EnemyAttackPredictionEnabled && ModData.Settings.CombatDamagePredictionEnabled)
        {
            simulator.SimulateEnemyTurn(player);
        }
    }
}
