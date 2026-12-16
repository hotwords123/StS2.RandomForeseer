using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Attack;

/// <summary>Mirrors <see cref="AimPower"/>.</summary>
internal static class AimPowerMirrors
{
    public static void BeforeAttack(AimPower power, BeforeAttackMirrorContext context)
    {
        var command = context.Command;
        if (command.Attacker != power.Owner ||
            !command.DamageProps.IsPoweredAttack() ||
            !command.DamageProps.HasFlag(ValueProp.FromArrow) ||
            command.ModelSource is not null and not CardModel)
        {
            return;
        }

        var state = GetState(power, context);
        if (state.CommandToModify is null)
        {
            state.CommandToModify = command;
            state.AmountWhenAttackStarted = context.State.GetPowerAmount(power);
        }
    }

    public static decimal ModifyDamageAdditive(AimPower power, ModifyDamageMirrorContext context)
    {
        if (context.Dealer != power.Owner ||
            !context.Props.IsPoweredAttack() ||
            !context.Props.HasFlag(ValueProp.FromArrow))
        {
            return 0m;
        }

        var command = GetState(power, context).CommandToModify;
        if (command is not null &&
            context.CardSource is not null &&
            !context.CardSource.References(command.ModelSource))
        {
            return 0m;
        }

        var amount = context.State.GetPowerAmount(power);
        return context.CardSource?.Preview is HeavyShot heavyShot
            ? heavyShot.ModifyAimAmount(amount)
            : amount;
    }

    public static void AfterAttack(AimPower power, AfterAttackMirrorContext context)
    {
        var state = GetState(power, context);
        if (context.Command == state.CommandToModify)
        {
            // Vanilla keeps the command bound if Aim gained during the attack leaves this instance in play.
            context.Simulator.ModifyPowerAmount(power, -state.AmountWhenAttackStarted, null, null);
        }
    }

    private static State GetState(AimPower power, CombatMirrorContext context) =>
        context.StateStore.Get(power, () => new State(power.GetInternalData<AimPower.Data>()));

    private sealed class State(AimPower.Data data)
    {
        public AttackCommand? CommandToModify { get; set; } = data.commandToModify;

        public int AmountWhenAttackStarted { get; set; } = data.amountWhenAttackStarted;
    }
}
