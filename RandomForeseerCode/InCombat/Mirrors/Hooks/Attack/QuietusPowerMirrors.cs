using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.InCombat.Mirrors.Hooks.Damage;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Attack;

/// <summary>Mirrors <see cref="QuietusPower"/>.</summary>
internal static class QuietusPowerMirrors
{
    public static void BeforeAttack(QuietusPower power, BeforeAttackMirrorContext context)
    {
        var command = context.Command;
        if (command.Attacker == power.Owner &&
            command.DamageProps.IsPoweredAttack() &&
            command.DamageProps.HasFlag(ValueProp.FromArrow) &&
            command.ModelSource is null or CardModel)
        {
            GetState(power, context).CommandToModify ??= command;
        }
    }

    public static decimal ModifyDamageMultiplicative(QuietusPower power, ModifyDamageMirrorContext context)
    {
        if (context.Dealer != power.Owner ||
            !context.Props.IsPoweredAttack() ||
            !context.Props.HasFlag(ValueProp.FromArrow))
        {
            return 1m;
        }

        var command = GetState(power, context).CommandToModify;
        if (command is not null &&
            context.CardSource is not null &&
            !context.CardSource.References(command.ModelSource))
        {
            return 1m;
        }

        return context.State.GetPowerAmount(power);
    }

    public static void AfterAttack(QuietusPower power, AfterAttackMirrorContext context)
    {
        if (context.Command == GetState(power, context).CommandToModify)
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static State GetState(QuietusPower power, CombatMirrorContext context) =>
        context.StateStore.Get(power, () => new State(power.GetInternalData<QuietusPower.Data>()));

    private sealed class State(QuietusPower.Data data)
    {
        public AttackCommand? CommandToModify { get; set; } = data.commandToModify;
    }
}
