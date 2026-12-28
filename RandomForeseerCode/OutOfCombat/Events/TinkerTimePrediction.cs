using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat.Events;

internal static class TinkerTimePrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(TinkerTime tinkerTime, EventOption option)
    {
        if (!TinkerTimeOptions.ByKey.TryGetValue(option.TextKey, out var choices))
        {
            return [];
        }

        var cards = choices.CreatePreviews(tinkerTime.Owner!, tinkerTime.Rng.Clone());
        return [TinkerTimeOptions.RemoveVanillaCard(), .. cards.ToPredictionHoverTips()];
    }
}
