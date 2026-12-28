using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Rewards;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="HealRestSiteOption"/>.</summary>
internal static class HealRestSiteOptionMirrors
{
    /// <summary>Mirrors the rewards from <see cref="HealRestSiteOption.ExecuteRestSiteHeal"/>.</summary>
    public static void ExecuteRestSiteHeal(RunContext context, Player player, bool isMimicked)
    {
        // Healing and vanilla AfterRestSiteHeal effects change HP or relic status only.
        // Populate in listener order before the reward page sorts the offers for display.
        List<Reward> rewards = [];
        ModifyRestSiteHealRewardsMirrors.Invoke(context, player, rewards, isMimicked);
        if (rewards.Count > 0)
        {
            RewardsCmdMirrors.OfferCustom(context, player, rewards);
        }
    }
}
