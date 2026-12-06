using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.InCombat.Controllers;

namespace RandomForeseer.InCombat.UI;

internal static class CombatCardHoverTipProvider
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(Control owner)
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
}
