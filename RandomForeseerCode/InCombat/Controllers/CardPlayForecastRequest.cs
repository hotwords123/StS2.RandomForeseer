using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.GameActions;
using RandomForeseer.InCombat.UI;

namespace RandomForeseer.InCombat.Controllers;

/// <summary>Pairs local card play requests with their queued actions.</summary>
/// <remarks>
/// A multiplayer client receives a new action instance from the host. Keep requests in order for each card
/// and target, including plays without a snapshot, so a late response consumes its own request.
/// </remarks>
internal sealed class CardPlayForecastRequest
{
    private readonly NetCombatCard _card;
    private readonly uint? _targetId;
    private readonly ConfirmedPlay? _confirmedPlay;

    private static readonly List<CardPlayForecastRequest> Pending = [];

    private CardPlayForecastRequest(PlayCardAction play, ConfirmedPlay? confirmedPlay)
    {
        _card = play.NetCombatCard;
        _targetId = play.TargetId;
        _confirmedPlay = confirmedPlay;
    }

    /// <summary>Records a manual play before the game sends the enqueue request.</summary>
    /// <param name="play">The local action before synchronization.</param>
    /// <param name="confirmedPlay">The retained forecast, or null for a request without a preview.</param>
    /// <returns>The request to roll back with <see cref="RequestFailed"/> if enqueueing throws.</returns>
    public static CardPlayForecastRequest Register(PlayCardAction play, ConfirmedPlay? confirmedPlay)
    {
        var request = new CardPlayForecastRequest(play, confirmedPlay);
        Pending.Add(request);
        return request;
    }

    /// <summary>Withdraws the failed request and returns its forecast for cleanup.</summary>
    public ConfirmedPlay? RequestFailed()
    {
        Pending.Remove(this);
        return _confirmedPlay;
    }

    /// <summary>Consumes the oldest request matching the queued card and target, even if its forecast is null.</summary>
    public static ConfirmedPlay? Take(PlayCardAction play)
    {
        var index = Pending.FindIndex(request =>
            request._card == play.NetCombatCard && request._targetId == play.TargetId);
        if (index < 0)
        {
            return null;
        }

        var request = Pending[index];
        Pending.RemoveAt(index);
        return request._confirmedPlay;
    }

    /// <summary>Discards unmatched requests when the combat ends or the room is left.</summary>
    public static void ClearPendingRequests() => Pending.Clear();
}
