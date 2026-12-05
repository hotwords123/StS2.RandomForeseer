namespace RandomForeseer.InCombat;

/// <summary>Owns the active interaction and publishes its result alongside the independent end-turn forecast.</summary>
internal static class CombatPredictionController
{
    private static CombatPredictionProjection? _endTurn;

    public static CombatInteractionSession? Session { get; private set; }

    public static bool CanActivate(CombatInteractionMode mode) =>
        mode == CombatInteractionMode.Use || Session?.Mode != CombatInteractionMode.Use;

    public static void Activate(CombatInteractionSession session)
    {
        Session?.Dispose();
        Session = session;
        InteractionChanged(session);
    }

    public static void InteractionChanged(CombatInteractionSession session)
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

        Session = null;
        session.Dispose();
        Publish();
    }

    public static void RefreshEndTurn()
    {
        _endTurn = null;
        try
        {
            _endTurn = EndTurnPrediction.Predict();
        }
        finally
        {
            // Publish the cleared result if prediction fails. The refresh controller reports the exception.
            Publish();
        }
    }

    public static void ClearEndTurn()
    {
        _endTurn = null;
        Publish();
    }

    public static void Clear()
    {
        Session?.Dispose();
        Session = null;
        _endTurn = null;
        Publish();
    }

    private static void Publish() =>
        CombatPredictionProjectionController.SetPredictions(Session?.Projection, _endTurn);
}
