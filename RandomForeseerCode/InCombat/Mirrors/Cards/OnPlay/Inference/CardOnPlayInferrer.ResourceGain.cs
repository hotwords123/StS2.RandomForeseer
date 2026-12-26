using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo EnergyGetter =
        AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.Energy));
    private static readonly MethodInfo StarsGetter =
        AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.Stars));

    private bool TryMatchOwnerResourceGain(
        int index,
        MethodInfo method,
        [NotNullWhen(true)] out PlayStep? action)
    {
        action = null;
        var code = Body.Instructions;
        var cursor = index - 1;
        if (method.GetParameters() is not [var amount, var player] ||
            amount.ParameterType != typeof(decimal) || player.ParameterType != typeof(Player) ||
            !TryReadOwnerPlayer(ref cursor))
        {
            return false;
        }

        // Match the corresponding resource's BaseValue or IntValue converted to decimal.
        var energy = method.Name == nameof(PlayerCmd.GainEnergy);
        var useInt = TryReadCall(code, ref cursor, DecimalFromInt);
        if (!TryReadDynamicVarGetter(code, ref cursor, useInt ? typeof(int) : typeof(decimal), out var getter) ||
            getter != (energy ? EnergyGetter : StarsGetter) ||
            !TryReadDynamicVars(ref cursor) ||
            !IsStraightLine(code, cursor + 1, index))
        {
            return false;
        }

        // Both commands return Task, so a direct await has no value to pop.
        if (Body.IsAsyncStateMachineBody
            ? !AwaitSites.Any(site => site.AwaitableProducerIndex == index && site.GetAwaiterIndex == index + 1)
            : index + 1 >= code.Count || code[index + 1].opcode != OpCodes.Ret)
        {
            return false;
        }

        action = energy
            ? (card, context) => context.Simulator.GainEnergy(
                card.Owner,
                useInt ? card.DynamicVars.Energy.IntValue : card.DynamicVars.Energy.BaseValue)
            : (card, context) => context.Simulator.GainStars(
                card.Owner,
                useInt ? card.DynamicVars.Stars.IntValue : card.DynamicVars.Stars.BaseValue);
        return true;
    }
}
