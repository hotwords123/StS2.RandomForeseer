using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.InCombat;
using RandomForeseer.InCombat.Controllers;

namespace RandomForeseer.Common.HoverTips;

internal static class CombatHoverTipProviders
{
    public static IReadOnlyList<IHoverTip> ForCard(Control owner)
    {
        if (owner is not NCardHolder { CardNode.Model: { IsMutable: true } card })
        {
            return [];
        }

        return owner switch
        {
            NHandCardHolder { _hand.CurrentMode: NPlayerHand.Mode.Play } =>
                CombatCardPredictionController.GetActiveHoverTips(card) ?? CombatCardPrediction.GetHoverTips(card),

            NHandCardHolder { _hand.CurrentMode: NPlayerHand.Mode.SimpleSelect } or NSelectedHandCardHolder =>
                CombatTransformPrediction.GetCardHoverTips(card),

            NGridCardHolder => CombatCardPrediction.GetHoverTips(card),

            _ => []
        };
    }

    public static IReadOnlyList<IHoverTip> ForPotion(Control owner)
    {
        var holder = owner as NPotionHolder ?? GetPotionHolderFromPopup(owner);

        return holder is { Potion.Model: { IsMutable: true } potion } &&
               potion is { Owner.RunState: RunState }
            ? PotionPrediction.GetHoverTips(potion)
            : [];
    }

    internal static NPotionHolder? GetPotionHolderFromPopup(Control owner) =>
        owner.GetAncestorOfType<NPotionPopup>() is { } popup &&
        ReferenceEquals(owner, popup._hoverTipBounds)
            ? popup._holder
            : null;
}
