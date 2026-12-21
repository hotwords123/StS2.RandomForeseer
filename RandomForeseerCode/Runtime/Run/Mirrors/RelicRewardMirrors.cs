using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RelicReward"/> for custom reward pages.</summary>
internal static class RelicRewardMirrors
{
    /// <summary>Mirrors <see cref="RelicReward(Player)"/>.</summary>
    public static RelicReward Create(Player player) => new(player);

    /// <summary>Mirrors <see cref="RelicReward(RelicModel, Player, Rng)"/>.</summary>
    public static RelicReward Create(RelicModel relic, Player player, Rng? rngOverride = null) =>
        new(relic, player, rngOverride);

    /// <summary>Mirrors <see cref="RelicReward(RelicRarity, Player, Rng)"/>.</summary>
    public static RelicReward Create(RelicRarity rarity, Player player, Rng? rngOverride = null) =>
        new(rarity, player, rngOverride);

    /// <summary>Mirrors <see cref="RelicReward.Populate"/>.</summary>
    public static void Populate(RelicReward reward, RunContext context)
    {
        if (reward.IsPopulated)
        {
            return;
        }

        var player = reward.Player;
        var relic = reward.Rarity switch
        {
            RelicRarity.None when reward._rngOverride is { } rng =>
                RelicFactoryMirrors.PullNextRelicFromFront(context, player, rng),

            RelicRarity.None => RelicFactoryMirrors.PullNextRelicForRewardFromFront(context, player),

            var rarity => RelicFactoryMirrors.PullNextRelicFromFront(context, player, rarity)
        };
        reward._relic = relic.ToMutable();
    }
}
