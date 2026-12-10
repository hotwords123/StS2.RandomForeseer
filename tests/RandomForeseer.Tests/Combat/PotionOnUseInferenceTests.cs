using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Mirrors.Potions.OnUse;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Combat;

/// <summary>
/// Exercises mixed effects and ordered group applications through <see cref="PotionOnUseInferrer"/>
/// using the installed game's OnUse IL.
/// </summary>
[Collection(GameTestCollection.Name)]
public sealed class PotionOnUseInferenceTests : GameTestBase
{
    [Fact]
    public void ShipInABottleInfersNextTurnBlockForSelectedPlayer()
    {
        using var combat = new TestCombat();
        ModelDb.Inject(typeof(BlockNextTurnPower));
        var target = combat.OtherPlayer.Creature;

        RunInferredUse<ShipInABottle>(combat, target);

        Assert.Equal(10, combat.Simulator.State.GetPowerAmount<BlockNextTurnPower>(target));
    }

    [Fact]
    public void PotionOfBindingAppliesDebuffsInOrderToAllEnemies()
    {
        using var combat = new TestCombat(enemyCount: 2);
        var protectedEnemy = combat.Enemy;
        var otherEnemy = combat.Source.Enemies[1];
        combat.ArrangePower<ArtifactPower>(protectedEnemy, 1);

        RunInferredUse<PotionOfBinding>(combat, target: null);

        var state = combat.Simulator.State;
        Assert.False(state.HasPower<WeakPower>(protectedEnemy));
        Assert.True(state.HasPower<VulnerablePower>(protectedEnemy));
        Assert.True(state.HasPower<WeakPower>(otherEnemy));
        Assert.True(state.HasPower<VulnerablePower>(otherEnemy));
    }

    private static void RunInferredUse<T>(TestCombat combat, Creature? target) where T : PotionModel
    {
        ModelDb.Inject(typeof(T));
        var potion = ModelDb.Potion<T>().ToMutable();
        potion.Owner = combat.Player;
        combat.BeginPrediction();

        var handler = PotionOnUseInferrer.Infer(typeof(T), AccessTools.Method(typeof(T), "OnUse"));
        Assert.NotNull(handler);
        handler(potion, new PotionOnUseMirrorContext
        {
            Simulator = combat.Simulator,
            Potion = potion,
            Target = target
        });
    }
}
