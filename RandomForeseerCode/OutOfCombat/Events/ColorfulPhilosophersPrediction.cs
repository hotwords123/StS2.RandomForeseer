using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat.Events;

internal static class ColorfulPhilosophersPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(ColorfulPhilosophers colorfulPhilosophers, EventOption option)
    {
        if (!option.TextKey.StartsWith(EventCardRewardOptions.PhilosopherPrefix, StringComparison.Ordinal))
        {
            return [];
        }

        var player = colorfulPhilosophers.Owner!;
        var count = colorfulPhilosophers.DynamicVars.Cards.IntValue;
        var context = new RunPredictionContext(player);
        var bundles = EventCardRewardOptions.PhilosopherRewards(player, option.TextKey)
            .Select(options => CardRewardPrediction.PredictCards(
                context,
                count,
                options.WithFlags(CardCreationFlags.IsCardReward)))
            .ToArray();

        return [.. bundles.ToPredictionCardBundleHoverTips()];
    }
}
