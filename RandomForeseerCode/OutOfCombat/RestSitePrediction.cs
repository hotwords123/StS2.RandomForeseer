using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat;

internal static class RestSitePrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(RestSiteOption option)
    {
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.RestSitePredictionEnabled)
        {
            return [];
        }

        if (Runtime.RuntimeRestSitePrediction.TryPredict(option, out var tips))
        {
            return tips;
        }

        return option switch
        {
            DigRestSiteOption => PredictDigTips(option.Owner),
            HealRestSiteOption => PredictRestTips(option.Owner),
            _ => []
        };
    }

    public static IReadOnlyList<IHoverTip> PredictDigTips(Player player)
    {
        var relics = OutOfCombatPredictionUtils.PredictRelicRewards(player, 1);
        return OutOfCombatPredictionUtils.RelicTipsWithPickup(player, relics);
    }

    public static IReadOnlyList<IHoverTip> PredictRestTips(Player player)
    {
        var context = new RunPredictionContext(player);
        var tips = new List<IHoverTip>();

        foreach (var relic in player.Relics.Where(relic => !relic.IsMelted))
        {
            switch (relic)
            {
                case DreamCatcher:
                {
                    var options = CardCreationOptions.ForRoom(player, RoomType.Monster)
                        .WithFlags(CardCreationFlags.IsCardReward);
                    tips.AddRange(CardRewardPrediction.PredictCards(context, 3, options).ToPredictionHoverTips());
                    break;
                }
                case TinyMailbox:
                {
                    var potions = PotionRewardPrediction.Generate(context, 2);
                    tips.AddRange(potions.ToPredictionHoverTips());
                    break;
                }
            }
        }

        return tips;
    }
}
