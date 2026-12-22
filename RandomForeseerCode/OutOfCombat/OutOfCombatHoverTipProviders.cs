using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rewards;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;

namespace RandomForeseer.OutOfCombat;

internal static class OutOfCombatHoverTipProviders
{
    public static IReadOnlyList<IHoverTip> ForDeckTransform(Control owner) =>
        owner is NGridCardHolder holder &&
        holder.GetAncestorOfType<NDeckTransformSelectScreen>() is { } screen &&
        screen._cardToTransformation.Target is IDeckTransformPreviewPredictor predictor
            ? predictor.GetHoverTips(holder.CardModel, screen._selectedCards)
            : [];

    public static IReadOnlyList<IHoverTip> ForEventOption(Control owner) =>
        owner is NEventOptionButton button
            ? EventOptionPrediction.GetHoverTips(button.Option)
            : [];

    public static IReadOnlyList<IHoverTip> ForMerchantEntry(Control owner) => owner switch
    {
        NMerchantCard { Entry: MerchantCardEntry cardEntry } =>
            MerchantRestockPrediction.GetHoverTips(cardEntry),

        NMerchantRelic { Entry: MerchantRelicEntry { Model: { } relic } relicEntry } =>
        [
            .. RelicPickupPrediction.GetHoverTips(relicEntry._player, relic),
            .. MerchantRestockPrediction.GetHoverTips(relicEntry)
        ],

        NMerchantPotion { Entry: MerchantPotionEntry { Model: { } potion } potionEntry } =>
        [
            .. PotionPrediction.GetHoverTips(potionEntry._player, potion),
            .. MerchantRestockPrediction.GetHoverTips(potionEntry)
        ],

        NBlitzMerchantSlot { Entry: BlitzMerchantEntry blitzEntry } =>
            BlitzMerchantPrediction.GetHoverTips(blitzEntry),

        _ => []
    };

    public static IReadOnlyList<IHoverTip> ForRewardButton(Control owner) => owner switch
    {
        NRewardButton { Reward: RelicReward { Relic: { } relic, Player: var player } } =>
            RelicPickupPrediction.GetHoverTips(player, relic),

        NRewardButton { Reward: PotionReward { Potion: { } potion, Player: var player } } =>
            PotionPrediction.GetHoverTips(player, potion),

        _ => []
    };

    public static IReadOnlyList<IHoverTip> ForRelicPickup(Control owner) => owner switch
    {
        NRelicBasicHolder { Relic.Model: { } relic }
            when owner.GetAncestorOfType<NChooseARelicSelection>() != null &&
                 LocalContext.GetMe(RunManager.Instance.State) is { } player =>
            RelicPickupPrediction.GetHoverTips(player, relic),

        NTreasureRoomRelicHolder { Relic.Model: { } relic }
            when LocalContext.GetMe(RunManager.Instance.State) is { } player =>
            RelicPickupPrediction.GetHoverTips(player, relic),

        _ => []
    };

    public static IReadOnlyList<IHoverTip> ForRestSite(Control owner) =>
        owner is NRestSiteButton button
            ? RestSitePrediction.GetHoverTips(button.Option)
            : [];
}
