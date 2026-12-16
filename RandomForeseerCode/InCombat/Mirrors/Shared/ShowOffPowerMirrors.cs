using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks.Arrow;
using RandomForeseer.InCombat.Mirrors.Hooks.Attack;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Death;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

/// <summary>Mirrors <see cref="ShowOffPower"/>.</summary>
internal static class ShowOffPowerMirrors
{
    public static void AfterArrowShot(ShowOffPower power, AfterArrowShotMirrorContext context)
    {
        if (context.Player.Creature == power.Owner && context.Arrow is not null && context.Source is not null)
        {
            GetState(power, context).ShotSource ??= context.Source;
        }
    }

    public static void BeforeAttack(ShowOffPower power, BeforeAttackMirrorContext context)
    {
        if (context.Command.Attacker != power.Owner)
        {
            return;
        }

        var state = GetState(power, context);
        if (state.ShotSource?.References(context.Command.ModelSource) == true)
        {
            state.ShotCommand ??= context.Command;
        }
    }

    public static void AfterDeath(ShowOffPower power, AfterDeathMirrorContext context)
    {
        var state = GetState(power, context);
        if (state.ShotCommand is null ||
            context.Source != state.ShotSource ||
            context.Creature.Side == power.Owner.Side ||
            context.WasRemovalPrevented ||
            !CountsAsKill(context.State, context.Creature))
        {
            return;
        }

        state.ShotSource = null;
        state.ShotCommand = null;
        if (power.ShowOffInstance is { } instance &&
            context.State.FindCard(instance)?.MutablePreview is ShowOff preview)
        {
            // IncreaseAim also updates DeckVersion. Only the combat copy can be played again in this prediction.
            preview.IncreasedAim += context.State.GetPowerAmount(power);
            preview.UpdateAim();
        }

        context.Simulator.RemovePower(power);
    }

    public static void AfterAttack(ShowOffPower power, AfterAttackMirrorContext context)
    {
        if (context.Command == GetState(power, context).ShotCommand)
        {
            context.Simulator.RemovePower(power);
        }
    }

    public static void AfterCardPlayed(ShowOffPower power, AfterCardPlayedMirrorContext context)
    {
        if (GetState(power, context).ShotSource == context.Card)
        {
            context.Simulator.RemovePower(power);
        }
    }

    /// <summary>Mirrors <see cref="ShowOffPower.CountsAsKill"/>.</summary>
    private static bool CountsAsKill(CombatPredictionState state, Creature target)
    {
        return state.GetPowers(target).All(power => power switch
        {
            IllusionPower => false,
            MinionPower => true,
            _ => PowerMirrors.ShouldOwnerDeathTriggerFatal(power, state)
        });
    }

    private static State GetState(ShowOffPower power, CombatMirrorContext<AbstractModel> context) =>
        context.StateStore.Get<State>(power);

    private sealed class State
    {
        public PredictedCard? ShotSource { get; set; }

        public AttackCommand? ShotCommand { get; set; }
    }
}
