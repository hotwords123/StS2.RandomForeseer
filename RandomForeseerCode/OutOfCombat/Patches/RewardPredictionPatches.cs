using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Rewards;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(NRewardsScreen), nameof(NRewardsScreen.ShowScreen))]
internal static class RewardScreenPredictionContextPatch
{
    // Initial focus can request hover tips while ShowScreen is still opening the page.
    private static void Prefix(RewardsSet set)
    {
        RewardPagePredictionContext.Register(set);
    }
}
