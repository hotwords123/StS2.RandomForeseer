using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.Common.HoverTips;
using RandomForeseer.Data;

namespace RandomForeseer.InCombat;

internal static class CombatCardPredictionController
{
    private static CardPredictionSession? _session;

    public static void OnCardHover(NHandCardHolder holder, bool isHovered)
    {
        if (isHovered && holder._hand.CurrentMode == NPlayerHand.Mode.Play)
        {
            BeginSession(CombatPredictionInteractionMode.Hover, holder);
        }
        else
        {
            EndSession(CombatPredictionInteractionMode.Hover, holder);
        }
    }

    public static void OnCardSelectionStarted(NPlayerHand hand)
    {
        if (_session is { Mode: CombatPredictionInteractionMode.Hover } session &&
            ReferenceEquals(session.Holder._hand, hand))
        {
            EndSession(CombatPredictionInteractionMode.Hover, session.Holder);
        }
    }

    public static void OnCardPlayStarted(NHandCardHolder holder)
    {
        BeginSession(CombatPredictionInteractionMode.Action, holder);
    }

    public static void OnCardPlayTargetingStarting(Control control)
    {
        if (_session is not { Mode: CombatPredictionInteractionMode.Action, IsTargeting: false } session ||
            !ReferenceEquals(control, session.Holder.CardNode))
        {
            return;
        }

        session.BeginTargeting(NTargetManager.Instance);
    }

    public static void OnCardPlayCleanedUp(NHandCardHolder holder)
    {
        PredictionHoverTipSetHelper.RemoveOwnedHoverTipSet(holder);
        EndSession(CombatPredictionInteractionMode.Action, holder);
    }

    public static IReadOnlyList<IHoverTip>? GetActiveHoverTips(CardModel card)
    {
        if (_session is not { } session || session.Source != card)
        {
            return null;
        }

        return session.Projection?.HoverTips ?? [];
    }

    private static void OnProjectionChanged(CardPredictionSession session)
    {
        if (session != _session || !session.IsTargeting)
        {
            return;
        }

        ShowCardPlayHoverTips(session);
    }

    private static void BeginSession(CombatPredictionInteractionMode mode, NHandCardHolder holder)
    {
        var settings = ModData.Settings;

        if (!settings.IsPredictionEnabled || !settings.CardPlayPredictionEnabled ||
            !CombatManager.Instance.IsInProgress ||
            holder.CardModel is not { Owner.Creature.CombatState: not null } card ||
            _session?.Mode > mode)
        {
            return;
        }

        var session = new CardPredictionSession(card, holder, mode);
        session.ProjectionChanged += () => OnProjectionChanged(session);

        var previousSession = _session;
        _session = session;
        try
        {
            session.RefreshUntargeted();
        }
        finally
        {
            // Let the new session take projection ownership before releasing the old one. Disposing first would
            // briefly clear the shared UI and refresh end-turn prediction before the new projection replaces it.
            previousSession?.Dispose();
        }
    }

    private static void EndSession(CombatPredictionInteractionMode mode, NHandCardHolder holder)
    {
        // On a successful play, vanilla reparents the NCard away from the holder before
        // NCardPlay.Cleanup postfix runs, so holder.CardModel may already be null here.
        // The NHandCardHolder reference itself is stable for the play lifecycle.
        if (_session is not { } session || session.Mode != mode || !ReferenceEquals(session.Holder, holder))
        {
            return;
        }

        _session = null;
        session.Dispose();
    }

    private static void ShowCardPlayHoverTips(CardPredictionSession session)
    {
        var holder = session.Holder;
        PredictionHoverTipSetHelper.RemoveOwnedHoverTipSet(holder);
        if (session.Projection?.HoverTips is not { Count: > 0 })
        {
            return;
        }

        // NTargetManager blocks normal hover tips while selecting a target. This tooltip is an
        // explicit card-play prediction surface, so temporarily bypass that global block.
        var shouldBlockHoverTips = NHoverTipSet.shouldBlockHoverTips;
        NHoverTipSet.shouldBlockHoverTips = false;
        try
        {
            PredictionHoverTipSetHelper.EnsureHoverTipSet(holder)?.SetAlignmentForCardHolder(holder);
        }
        finally
        {
            NHoverTipSet.shouldBlockHoverTips = shouldBlockHoverTips;
        }
    }

    private sealed class CardPredictionSession(
        CardModel card,
        NHandCardHolder holder,
        CombatPredictionInteractionMode mode)
        : CombatPredictionInteractionSession(mode)
    {
        public override AbstractModel Source => card;

        public NHandCardHolder Holder { get; } = holder;

        protected override CombatPredictionProjection? Predict(Creature? target)
        {
            return CombatCardPrediction.Predict(card, target, includeTurnEnd: true);
        }
    }
}
