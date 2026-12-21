using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat.Events;

internal static class WarHistorianRepyPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(WarHistorianRepy warHistorianRepy, EventOption option)
    {
        if (option.TextKey != "WAR_HISTORIAN_REPY.pages.INITIAL.options.UNLOCK_CHEST")
        {
            return [];
        }

        var player = warHistorianRepy.Owner!;
        var context = new RunPredictionContext(player);
        var potions = PotionRewardPrediction.Generate(context, 2);
        var relics = OutOfCombatPredictionUtils.PredictRelicRewards(context, 2);
        return [
            .. potions.ToPredictionHoverTips(),
            .. OutOfCombatPredictionUtils.RelicTipsWithPickup(player, relics)
        ];
    }
}
