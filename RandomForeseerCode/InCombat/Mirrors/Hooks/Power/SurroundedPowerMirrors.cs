using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;
using RandomForeseer.InCombat.Mirrors.Hooks.Death;
using RandomForeseer.InCombat.Mirrors.Hooks.Potion;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

internal static class SurroundedPowerMirrors
{
    public static void BeforeCardPlayed(SurroundedPower power, BeforeCardPlayedMirrorContext context)
    {
        if (context.CardPlay.Target is { } target && context.PreviewCard.Owner == power.Owner.Player)
        {
            UpdateDirection(power, context, target);
        }
    }

    public static void BeforePotionUsed(SurroundedPower power, BeforePotionUsedMirrorContext context)
    {
        if (context.Simulator.IsInProgress && context.Target is { } target &&
            context.Potion.Owner == power.Owner.Player)
        {
            UpdateDirection(power, context, target);
        }
    }

    public static void AfterDeath(SurroundedPower power, AfterDeathMirrorContext context)
    {
        if (context.WasRemovalPrevented || context.Creature.Side == power.Owner.Side)
        {
            return;
        }

        var enemies = context.State.HittableEnemies;
        if (enemies.Count > 0 &&
            (enemies.All(context.State.HasPower<BackAttackLeftPower>) ||
             enemies.All(context.State.HasPower<BackAttackRightPower>)))
        {
            UpdateDirection(power, context, enemies[0]);
        }
    }

    public static decimal ModifyDamageMultiplicative(SurroundedPower power, ModifyDamageMirrorContext context)
    {
        if (context.Dealer is not { } dealer || context.Target != power.Owner)
        {
            return 1m;
        }

        return GetState(power, context).Facing switch
        {
            SurroundedPower.Direction.Right when context.State.HasPower<BackAttackLeftPower>(dealer) => 1.5m,
            SurroundedPower.Direction.Left when context.State.HasPower<BackAttackRightPower>(dealer) => 1.5m,
            _ => 1m
        };
    }

    /// <summary>Mirrors <see cref="SurroundedPower.UpdateDirection"/>.</summary>
    private static void UpdateDirection(SurroundedPower power, CombatMirrorContext<AbstractModel> context, Creature target)
    {
        var state = GetState(power, context);
        if (state.Facing == SurroundedPower.Direction.Right && context.State.HasPower<BackAttackLeftPower>(target))
        {
            state.Facing = SurroundedPower.Direction.Left;
        }
        else if (state.Facing == SurroundedPower.Direction.Left && context.State.HasPower<BackAttackRightPower>(target))
        {
            state.Facing = SurroundedPower.Direction.Right;
        }
    }

    private static State GetState(SurroundedPower power, CombatMirrorContext<AbstractModel> context) =>
        context.StateStore.Get(power, () => new State(power));

    private sealed class State(SurroundedPower power)
    {
        public SurroundedPower.Direction Facing { get; set; } = power.Facing;
    }
}
