using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;

namespace RandomForeseer.OutOfCombat;

internal static class CardRewardAfterGenerated
{
    private static readonly HashSet<MethodInfo> WarnedHandlers = [];

    public static Action? Get(CardReward reward) => AfterGenerated(reward);

    // The local function captures the live reward. Identify it without invoking it or
    // depending on compiler-assigned display class numbers. Blitz excludes Driftwood.
    public static bool IsUpgrade(Action handler)
    {
        var method = handler.Method;
        if (method.DeclaringType?.DeclaringType == typeof(TheFutureOfPotions) &&
            method.Name.StartsWith("<Trade>g__UpgradeCardsInReward|", StringComparison.Ordinal))
        {
            return true;
        }

        if (WarnedHandlers.Add(method))
        {
            Entry.Logger.Warn(
                "Card reward prediction does not safely mirror CardReward.AfterGenerated handler " +
                $"{method.DeclaringType?.FullName}.{method.Name}; preview may omit that modifier.");
        }

        return false;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(CardReward.AfterGenerated))]
    private static extern ref Action? AfterGenerated(CardReward reward);
}
