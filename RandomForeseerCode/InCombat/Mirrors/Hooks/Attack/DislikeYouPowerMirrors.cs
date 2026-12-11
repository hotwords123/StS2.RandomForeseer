using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Attack;

internal static class DislikeYouPowerMirrors
{
    public static void BeforeAttack(DislikeYouPower power, BeforeAttackMirrorContext context)
    {
        var command = context.Command;
        if (command.SingleTarget == power.Owner &&
            command.ModelSource is null or CardModel &&
            command.DamageProps.IsPoweredAttack() &&
            command.DamageProps.HasFlag(ValueProp.FromArrow))
        {
            GetState(power, context).CommandToModify ??= command;
        }
    }

    public static void AfterAttack(DislikeYouPower power, AfterAttackMirrorContext context)
    {
        if (context.Command == GetState(power, context).CommandToModify)
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static State GetState(DislikeYouPower power, CombatMirrorContext context)
    {
        return context.StateStore.Get(power, () => new State(power));
    }

    private sealed class State(DislikeYouPower power)
    {
        public AttackCommand? CommandToModify { get; set; } = power.GetInternalData<DislikeYouPower.Data>().commandToModify;
    }
}
