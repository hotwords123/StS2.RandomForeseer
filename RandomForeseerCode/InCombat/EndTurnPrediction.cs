using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat;

internal static class EndTurnPrediction
{
    public static CombatPredictionProjection? Predict()
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.EndTurnPredictionEnabled ||
            CombatManager.Instance.LiveCombatState is not { CurrentSide: CombatSide.Player } combatState ||
            RunManager.Instance.ActionQueueSynchronizer.CombatState != ActionSynchronizerCombatState.PlayPhase ||
            LocalContext.GetMe(combatState) is not { } player)
        {
            return null;
        }

        using var session = new CombatPredictionSession(combatState);
        var simulator = session.Simulator;
        Simulate(simulator, player);
        return CombatPredictionProjector.Project(simulator.History, rootFrame: null, playerFilter: player);
    }

    public static void Simulate(CombatPredictionSimulator simulator, Player player)
    {
        simulator.SimulateEndPlayerTurn();
        if (ModData.Settings.EnemyAttackPredictionEnabled && ModData.Settings.CombatDamagePredictionEnabled)
        {
            simulator.SimulateEnemyTurn(player);
        }
    }
}
