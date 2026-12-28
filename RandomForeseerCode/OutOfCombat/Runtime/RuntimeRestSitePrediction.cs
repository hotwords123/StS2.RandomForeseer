using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.HoverTips;
using RandomForeseer.Data;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeRestSitePrediction
{
    public static bool TryPredict(
        RestSiteOption option,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        if (option is not HealRestSiteOption and not DigRestSiteOption)
        {
            tips = null;
            return false;
        }

        return RunPrediction.TryWithRuntime(
            option.Owner.RunState,
            "rest_site_prediction",
            option.OptionId,
            context => Predict(context, option),
            out tips);
    }

    private static List<IHoverTip> Predict(RunContext context, RestSiteOption option)
    {
        var player = context.GetClone(option.Owner);
        switch (option)
        {
            case HealRestSiteOption:
                HealRestSiteOptionMirrors.ExecuteRestSiteHeal(context, player, isMimicked: false);
                break;

            case DigRestSiteOption:
                var relic = RelicFactoryMirrors.PullNextRelicForRewardFromFront(context, player).ToMutable();
                RelicCmdMirrors.Obtain(context, relic, player);
                break;

            default:
                throw new InvalidOperationException($"Unexpected RestSiteOption type {option.GetType().Name}");
        }

        return new RunPredictionProjector(ModData.Settings).Project(context.RunHistory);
    }
}
