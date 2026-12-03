using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Combat;

/// <summary>
/// Verifies <see cref="DieForYouPower"/> and <see cref="WuppysLoyaltyPower"/> damage redirection and simulated liveness checks,
/// plus <see cref="IntangiblePower"/> and <see cref="BeatingRemnant"/> HP-loss caps through
/// <see cref="ModifyHpLostMirrors"/> across the simulated combat boundary.
/// </summary>
/// <remarks>Death states are arranged explicitly; complete death processing and combat teardown are outside this suite.</remarks>
[Collection(GameTestCollection.Name)]
public sealed class HpLossTests : GameTestBase
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PetsRedirectOnlyPoweredOwnerDamageWhileAliveInPrediction(bool beforeBlock)
    {
        using var combat = new TestCombat();
        ModelDb.Inject(typeof(TenHpMonster));
        var pet = combat.Source.CreateCreature(ModelDb.Monster<TenHpMonster>().ToMutable(), CombatSide.Player, null);
        combat.Source.AddCreature(pet);
        combat.Player.PlayerCombatState!.AddPetInternal(pet);
        if (beforeBlock)
        {
            combat.ArrangePower<WuppysLoyaltyPower>(pet, 1);
        }
        else
        {
            combat.ArrangePower<DieForYouPower>(pet, 1);
        }
        combat.Player.Creature._block = 3;
        combat.BeginPrediction();
        Creature Target(Creature target, ValueProp props) => beforeBlock
            ? HookMirrors.ModifyPreBlockDamageTarget(combat.Simulator, target, 8, props, combat.Enemy) ?? target
            : HookMirrors.ModifyUnblockedDamageTarget(combat.Simulator, target, 8, props, combat.Enemy);
        Assert.Same(pet, Target(combat.Player.Creature, ValueProp.Move));
        Assert.Same(combat.Player.Creature, Target(combat.Player.Creature, ValueProp.Unpowered));
        Assert.Same(combat.OtherPlayer.Creature, Target(combat.OtherPlayer.Creature, ValueProp.Move));
        combat.Simulator.State.GetCreature(pet).LoseHp(10);
        Assert.Same(combat.Player.Creature, Target(combat.Player.Creature, ValueProp.Move));
        Assert.False(HookMirrors.ShouldAllowHitting(combat.Simulator, pet));
        Assert.True(pet.IsAlive);
        var playerState = combat.Simulator.State.GetCreature(combat.Player.Creature);
        var hpBefore = playerState.CurrentHp;
        var blockBefore = playerState.Block;

        combat.Simulator.Damage([combat.Player.Creature], 8, ValueProp.Move, pet, null, null);

        Assert.Equal(hpBefore, playerState.CurrentHp);
        Assert.Equal(blockBefore, playerState.Block);
        Assert.Empty(combat.Simulator.History.OfType<CombatPredictionDamageReceivedEntry>());
    }

    [Fact]
    public void DieForYouChecksShadowLivenessOfAnyQueriedCreature()
    {
        using var combat = new TestCombat();
        combat.ArrangePower<DieForYouPower>(combat.Player.Creature, 1);
        combat.BeginPrediction();
        Assert.True(HookMirrors.ShouldAllowHitting(combat.Simulator, combat.OtherPlayer.Creature));
        // Keep the enemy alive so combat-ending guards do not bypass listeners.
        combat.Simulator.State.GetCreature(combat.OtherPlayer.Creature).LoseHp(100);
        Assert.False(HookMirrors.ShouldAllowHitting(combat.Simulator, combat.OtherPlayer.Creature));
        Assert.True(combat.OtherPlayer.Creature.IsAlive);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HpCapsUseShadowCombatBoundaryAndPreserveOtherTargetsAndSmallLosses(bool remnant)
    {
        using var combat = new TestCombat();
        AbstractModel listener = remnant ? combat.ArrangeRelic<BeatingRemnant>(combat.Player)
            : combat.ArrangePower<IntangiblePower>(combat.Player.Creature, 1);
        combat.BeginPrediction();
        decimal Query(Creature target, decimal amount) => ModifyHpLostMirrors.InvokeAfterOsty(listener, new()
        {
            Simulator = combat.Simulator,
            Target = target,
            Amount = amount,
            Props = ValueProp.Unpowered,
            Dealer = null,
            CardSource = null
        });
        Assert.Equal(remnant ? 20m : 1m, Query(combat.Player.Creature, 30));
        Assert.Equal(30m, Query(combat.OtherPlayer.Creature, 30));
        Assert.Equal(0m, Query(combat.Player.Creature, 0));
        Assert.Equal(0.5m, Query(combat.Player.Creature, 0.5m));
        combat.Simulator.LoseCombat();
        Assert.True(combat.Simulator.CheckWinCondition());
        Assert.Equal(30m, Query(combat.Player.Creature, 30));
    }
}
