using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens;
using MegaCrit.Sts2.Core.Rewards;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(NRewardsScreen), nameof(NRewardsScreen.ShowScreen))]
internal static class RewardScreenPredictionContextPatch
{
    private static void Postfix(RewardsSet set)
    {
        RewardPagePredictionContext.Register(set);
    }
}
