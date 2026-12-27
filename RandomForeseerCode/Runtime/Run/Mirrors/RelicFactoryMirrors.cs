using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RelicFactory"/> on the copied relic grab bags.</summary>
internal static class RelicFactoryMirrors
{
    /// <summary>Mirrors <see cref="RelicFactory.PullNextRelicForRewardFromFront"/>.</summary>
    public static RelicModel PullNextRelicForRewardFromFront(RunContext context, Player player)
    {
        context.RequirePredictionPlayer(player);
        return PullFromFront(player, RelicFactory.RollRarityForReward(player), static _ => true);
    }

    /// <summary>Mirrors <see cref="RelicFactory.PullNextRelicFromFront(Player, Rng)"/>.</summary>
    /// <remarks>Supply a prediction-owned RNG.</remarks>
    public static RelicModel PullNextRelicFromFront(RunContext context, Player player, Rng rng)
    {
        context.RequirePredictionPlayer(player);
        return PullFromFront(player, RelicFactory.RollRarity(rng), static _ => true);
    }

    /// <summary>Mirrors <see cref="RelicFactory.PullNextRelicFromFront(Player, RelicRarity)"/>.</summary>
    public static RelicModel PullNextRelicFromFront(RunContext context, Player player, RelicRarity rarity) =>
        PullNextRelicFromFront(context, player, rarity, static _ => true);

    /// <summary>Mirrors <see cref="RelicFactory.PullNextRelicFromFront(Player, RelicRarity, Func{RelicModel, bool})"/>.</summary>
    public static RelicModel PullNextRelicFromFront(
        RunContext context,
        Player player,
        RelicRarity rarity,
        Func<RelicModel, bool> filter)
    {
        context.RequirePredictionPlayer(player);
        return PullFromFront(player, rarity, filter);
    }

    /// <summary>Mirrors <see cref="RelicFactory.PullNextRelicFromBack"/>.</summary>
    public static RelicModel PullNextRelicFromBack(
        RunContext context,
        Player player,
        RelicRarity rarity,
        Func<RelicModel, bool> filter)
    {
        context.RequirePredictionPlayer(player);
        var relic = player.RelicGrabBag.PullFromBack(rarity, filter, player.RunState) ?? RelicFactory.FallbackRelic;
        player.RunState.SharedRelicGrabBag.Remove(relic);
        return relic;
    }

    private static RelicModel PullFromFront(Player player, RelicRarity rarity, Func<RelicModel, bool> filter)
    {
        // The vanilla factory also consumes a global relic override. Only advance the copied bags.
        var relic = player.RelicGrabBag.PullFromFront(rarity, filter, player.RunState) ?? RelicFactory.FallbackRelic;
        player.RunState.SharedRelicGrabBag.Remove(relic);
        return relic;
    }
}
