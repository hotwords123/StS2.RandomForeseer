using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Potions;
using RandomForeseer.Common.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.Controllers;

/// <summary>Owns combat potion hover, use, targeting, and presentation sessions.</summary>
internal static class CombatPotionPredictionController
{
    private static PotionPredictionSession? Session => CombatPredictionController.Session as PotionPredictionSession;

    public static void OnPotionFocus(NPotionHolder holder)
    {
        if (!holder._isFocused)
        {
            BeginSession(CombatInteractionMode.Hover, holder);
        }
    }

    public static void OnPotionUnfocus(NPotionHolder holder)
    {
        EndSession(CombatInteractionMode.Hover, holder);
    }

    public static void OnPotionRemoved(NPotionHolder holder)
    {
        if (Session is { } session && ReferenceEquals(session.Holder, holder))
        {
            CombatPredictionController.Release(session);
        }
    }

    public static void OnPotionPopupOpen(NPotionHolder holder)
    {
        BeginSession(CombatInteractionMode.Use, holder);
    }

    public static void OnPotionTargetingStart(NPotionHolder holder)
    {
        if (Session is { Mode: CombatInteractionMode.Use, IsTargeting: false } session &&
            ReferenceEquals(session.Holder, holder))
        {
            session.BeginTargeting(NTargetManager.Instance);
        }
    }

    public static void OnPotionPopupClose(NPotionHolder holder)
    {
        if (Session is not { IsTargeting: true })
        {
            EndSession(CombatInteractionMode.Use, holder);
        }
    }

    public static IReadOnlyList<IHoverTip>? GetActiveHoverTips(PotionModel potion)
    {
        return Session is { } session && session.Source == potion
            ? session.Projection?.HoverTips ?? []
            : null;
    }

    private static void BeginSession(CombatInteractionMode mode, NPotionHolder holder)
    {
        var settings = ModData.Settings;

        if (!settings.IsPredictionEnabled || !settings.PotionPredictionEnabled ||
            !CombatManager.Instance.IsInProgress ||
            holder.Potion?.Model is not { Owner.Creature.CombatState: CombatState combatState } potion ||
            !combatState.IsPlayerPlayPhase() || !CombatPredictionController.CanActivate(mode))
        {
            return;
        }

        var session = new PotionPredictionSession(potion, holder, mode);
        CombatPredictionController.Activate(session);
    }

    private static void EndSession(CombatInteractionMode mode, NPotionHolder holder)
    {
        if (Session is not { } session || session.Mode != mode || !ReferenceEquals(session.Holder, holder))
        {
            return;
        }

        CombatPredictionController.Release(session);
    }

    private sealed class PotionPredictionSession(
        PotionModel potion,
        NPotionHolder holder,
        CombatInteractionMode mode)
        : CombatInteractionSession(mode)
    {
        public override AbstractModel Source => potion;

        public NPotionHolder Holder { get; } = holder;

        protected override void ShowTargetingHoverTips()
        {
            PredictionHoverTipSetHelper.WithHoverTipsUnblocked(() =>
                PredictionHoverTipSetHelper.EnsureHoverTipSet(Holder)?.SetAlignmentBelow(Holder.HoverTipPosition));
        }

        protected override void ClearTargetingHoverTips()
        {
            PredictionHoverTipSetHelper.RemoveOwnedHoverTipSet(Holder);
        }

        protected override void RefreshExistingHoverTips()
        {
            if (Mode == CombatInteractionMode.Hover)
            {
                if (NHoverTipSet._activeHoverTips.ContainsKey(Holder))
                {
                    NHoverTipSet.CreateAndShow(Holder, potion.HoverTips)?.SetAlignmentBelow(Holder.HoverTipPosition);
                }

                return;
            }

            if (Holder._popup is not { IsMarkedForRemoval: false } popup ||
                !NHoverTipSet._activeHoverTips.ContainsKey(popup._hoverTipBounds))
            {
                return;
            }

            PredictionHoverTipSetHelper.WithHoverTipsUnblocked(() =>
                NHoverTipSet.CreateAndShow(popup._hoverTipBounds, potion.HoverTips, HoverTipAlignment.Right));
        }

        protected override CombatActionPredictionProjection? Predict(Creature? target)
        {
            var settings = ModData.Settings;
            return settings.IsPredictionEnabled && settings.PotionPredictionEnabled
                ? CombatPotionPrediction.Predict(potion, target, includeTurnEnd: true)
                : null;
        }
    }
}
