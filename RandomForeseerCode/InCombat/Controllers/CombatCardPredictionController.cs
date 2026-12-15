using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.UI;

namespace RandomForeseer.InCombat.Controllers;

internal static class CombatCardPredictionController
{
    private static CardPredictionSession? Session => CombatPredictionController.Session as CardPredictionSession;

    public static void OnCardHover(NHandCardHolder holder, bool isHovered)
    {
        if (isHovered && holder._hand.CurrentMode == NPlayerHand.Mode.Play)
        {
            BeginSession(CombatInteractionMode.Hover, holder);
        }
        else
        {
            EndSession(CombatInteractionMode.Hover, holder);
        }
    }

    public static void OnCardSelectionStarted(NPlayerHand hand)
    {
        if (Session is { Mode: CombatInteractionMode.Hover } session &&
            ReferenceEquals(session.Holder._hand, hand))
        {
            EndSession(CombatInteractionMode.Hover, session.Holder);
        }
    }

    public static void OnCardPlayStarted(NHandCardHolder holder)
    {
        BeginSession(CombatInteractionMode.Use, holder);
    }

    public static void OnCardPlayTargetingStarting(Control control)
    {
        if (Session is { Mode: CombatInteractionMode.Use, IsTargeting: false } session &&
            ReferenceEquals(control, session.Holder.CardNode))
        {
            session.BeginTargeting(NTargetManager.Instance);
        }
    }

    public static void OnCardPlayCleanedUp(NHandCardHolder holder)
    {
        EndSession(CombatInteractionMode.Use, holder);
    }

    /// <summary>Captures the validated play's forecast and ends its interaction before enqueueing.</summary>
    /// <param name="play">The local action with the validated card and target.</param>
    /// <returns>The request to roll back if enqueueing fails.</returns>
    public static CardPlayForecastRequest OnManualPlayRequested(PlayCardAction play)
    {
        if (Session is not { Mode: CombatInteractionMode.Use, IsTargeting: false } session ||
            session.Source != play.NetCombatCard.ToCardModelOrNull() ||
            session.Target?.CombatId != play.TargetId)
        {
            return CardPlayForecastRequest.Register(play, null);
        }

        var request = CardPlayForecastRequest.Register(play, CombatPredictionDisplay.ConfirmPlay());
        CombatPredictionController.Release(session);
        return request;
    }

    /// <summary>Withdraws a failed enqueue without disturbing a newer preview.</summary>
    public static void OnManualPlayFailed(CardPlayForecastRequest request) =>
        CombatPredictionDisplay.ClearConfirmedPlay(request.RequestFailed());

    public static void OnCardHolderRemoved(NCardHolder holder)
    {
        if (Session is { } session && ReferenceEquals(session.Holder, holder))
        {
            CombatPredictionController.Release(session);
        }
    }

    public static IReadOnlyList<IHoverTip>? GetActiveHoverTips(CardModel card)
    {
        return Session is { } session && session.Source == card
            ? session.HoverTips
            : null;
    }

    private static void BeginSession(CombatInteractionMode mode, NHandCardHolder holder)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.CardPlayPredictionEnabled ||
            !CombatManager.Instance.IsInProgress ||
            holder.CardModel is not { Owner.Creature.CombatState: CombatState } card ||
            !CombatPredictionController.CanActivate(mode))
        {
            return;
        }

        var session = new CardPredictionSession(card, holder, mode);
        CombatPredictionController.Activate(session);
    }

    private static void EndSession(CombatInteractionMode mode, NHandCardHolder holder)
    {
        // On a successful play, vanilla reparents the NCard away from the holder before
        // NCardPlay.Cleanup postfix runs, so holder.CardModel may already be null here.
        // The NHandCardHolder reference itself is stable for the play lifecycle.
        if (Session is not { } session || session.Mode != mode || !ReferenceEquals(session.Holder, holder))
        {
            return;
        }

        CombatPredictionController.Release(session);
    }

    private sealed class CardPredictionSession(
        CardModel card,
        NHandCardHolder holder,
        CombatInteractionMode mode)
        : CombatInteractionSession(mode)
    {
        public override CardModel Source => card;

        public NHandCardHolder Holder { get; } = holder;

        /// <summary>Keep the preview through validation so confirmation can capture it before cleanup.</summary>
        protected override bool ReleaseOnTargetingFinished => false;

        protected override void ShowTargetingHoverTips()
        {
            PredictionHoverTipSetHelper.WithHoverTipsUnblocked(() =>
                PredictionHoverTipSetHelper.EnsureHoverTipSet(Holder)?.SetAlignmentForCardHolder(Holder));
        }

        protected override void ClearTargetingHoverTips()
        {
            PredictionHoverTipSetHelper.RemoveOwnedHoverTipSet(Holder);
        }

        protected override void RefreshExistingHoverTips()
        {
            if (Mode == CombatInteractionMode.Hover && Holder.CardModel is { } displayedCard &&
                NHoverTipSet._activeHoverTips.ContainsKey(Holder))
            {
                NHoverTipSet.CreateAndShow(Holder, displayedCard.HoverTips)?.SetAlignmentForCardHolder(Holder);
            }
        }

        protected override CombatActionPredictionProjection? Predict(Creature? target)
        {
            var settings = ModData.Settings;
            // Transform removes the original from hand before updating the existing card node.
            return card.Pile?.Type == PileType.Hand &&
                   settings.IsPredictionEnabled && settings.CardPlayPredictionEnabled
                ? CombatCardPrediction.Predict(card, target, includeTurnEnd: true)
                : null;
        }
    }
}
