using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class MerchantRestockPreview
{
    public static bool CanProcurePotion(MerchantPotionEntry entry)
    {
        // The player can free a slot after reading the preview, but cannot bypass a listener veto by doing so.
        return HookMirrors.ShouldProcurePotion(entry.Model!, entry.Player);
    }

    public static IReadOnlyList<IHoverTip> CreateCardTips(CardModel card, int cost)
    {
        return
        [
            CreateTextTip(card.Title, cost),
            PredictionHoverTipFactory.Card(card)
        ];
    }

    public static IReadOnlyList<IHoverTip> CreatePotionTips(PotionModel potion, int cost)
    {
        return
        [
            CreateTextTip(potion.Title.GetFormattedText(), cost),
            PredictionHoverTipFactory.Potion(potion)
        ];
    }

    public static IReadOnlyList<IHoverTip> CreateRelicTips(RelicModel relic, int cost)
    {
        return
        [
            CreateTextTip(relic.Title.GetFormattedText(), cost),
            PredictionHoverTipFactory.Relic(relic)
        ];
    }

    private static IHoverTip CreateTextTip(string modelName, int cost)
    {
        return PredictionHoverTipFactory.Text("merchant_restock", description =>
        {
            description.Add("Model", modelName);
            description.Add("Cost", cost);
        });
    }
}
