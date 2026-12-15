using MegaCrit.Sts2.Core.Combat;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.UI;

namespace RandomForeseer.InCombat.Controllers;

/// <summary>Owns the active interaction and publishes its result alongside the independent end-turn forecast.</summary>
internal static class CombatPredictionController
{
    private static CombatPredictionProjection? _endTurn;

    public static CombatInteractionSession? Session { get; private set; }

    public static bool CanActivate(CombatInteractionMode mode) =>
        mode == CombatInteractionMode.Use || Session?.Mode != CombatInteractionMode.Use;

    public static void Activate(CombatInteractionSession session)
    {
        EndInteraction();
        Session = session;
        session.Refresh(initial: true);
        Publish();
    }

    public static void RefreshInteraction(CombatInteractionSession session)
    {
        if (Session != session)
        {
            return;
        }

        session.Refresh();
        Publish();
    }

    public static void Release(CombatInteractionSession session)
    {
        if (Session != session)
        {
            return;
        }

        EndInteraction();
        Publish();
    }

    /// <summary>Publishes the final turn-end forecast without carrying over a card or potion preview.</summary>
    public static void RefreshForTurnEnd(CombatState combatState)
    {
        EndInteraction();
        RefreshCombat(combatState);
    }

    public static void RefreshCombat(CombatState combatState)
    {
        _endTurn = null;
        try
        {
            Session?.Refresh();
            _endTurn = EndTurnPrediction.Predict(combatState);
        }
        finally
        {
            // Publish the cleared result if prediction fails. The refresh controller reports the exception.
            Publish();
        }
    }

    public static void Clear()
    {
        EndInteraction();
        _endTurn = null;
        Publish();
    }

    private static void EndInteraction()
    {
        var session = Session;
        Session = null;
        session?.Dispose();
    }

    private static void Publish() =>
        CombatPredictionDisplay.SetPredictions(Session?.Projection, _endTurn);
}
