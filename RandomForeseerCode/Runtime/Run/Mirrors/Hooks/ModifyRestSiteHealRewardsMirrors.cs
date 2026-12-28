using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors <see cref="Hook.ModifyRestSiteHealRewards"/>.</summary>
internal static class ModifyRestSiteHealRewardsMirrors
{
    private delegate bool Handler(
        AbstractModel listener,
        RunContext context,
        Player player,
        List<Reward> rewards,
        bool isMimicked);

    private static readonly MethodMirrorRegistry<Handler> Registry = MirrorRegistry.Define<Handler>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyRestSiteHealRewards))!,
        static (_, _, _, _, _) => false);

    static ModifyRestSiteHealRewardsMirrors()
    {
        Registry.Register<DreamCatcher>(HandleDreamCatcher);
        Registry.Register<TinyMailbox>(HandleTinyMailbox);
    }

    public static void Invoke(RunContext context, Player player, List<Reward> rewards, bool isMimicked)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            Registry.GetInvoker(listener)(listener, context, player, rewards, isMimicked);
        }
    }

    private static bool HandleDreamCatcher(
        DreamCatcher relic,
        RunContext context,
        Player player,
        List<Reward> rewards)
    {
        if (player != relic.Owner)
        {
            return false;
        }

        var options = CardCreationOptions.ForRoom(player, RoomType.Monster);
        rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        return true;
    }

    private static bool HandleTinyMailbox(TinyMailbox relic, Player player, List<Reward> rewards)
    {
        if (player != relic.Owner)
        {
            return false;
        }

        rewards.Add(PotionRewardMirrors.Create(player));
        rewards.Add(PotionRewardMirrors.Create(player));
        return true;
    }
}
