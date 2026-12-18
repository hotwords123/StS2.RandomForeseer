using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;

namespace RandomForeseer.OutOfCombat.Events;

internal static class PotionCourierPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(PotionCourier potionCourier, EventOption option)
    {
        var player = potionCourier.Owner!;
        return option.TextKey == "POTION_COURIER.pages.INITIAL.options.RANSACK"
            ? OutOfCombatPredictionUtils.UniformPotionTips(player, PotionRarity.Uncommon)
            : [];
    }
}
