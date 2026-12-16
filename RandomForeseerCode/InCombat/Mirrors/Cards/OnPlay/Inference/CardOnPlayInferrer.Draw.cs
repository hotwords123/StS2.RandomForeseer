using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo CardOwnerGetter =
        AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.Owner));
    private static readonly MethodInfo CardsGetter =
        AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.Cards));

    private bool TryMatchOwnerDraw(
        int callIndex,
        MethodInfo method,
        [NotNullWhen(true)] out PlayStep? action)
    {
        var instructions = Body.Instructions;
        action = null;
        var parameters = method.GetParameters();
        // Typical two-argument form (receiver/context loads omitted):
        //   ... load card
        //   callvirt CardModel.get_Owner  // callIndex - 1
        //   call CardPileCmd.Draw         // callIndex
        // Both overloads assume the Owner getter belongs to the played card without tracing its receiver.
        if (parameters.Length == 2 &&
            parameters[0].ParameterType == typeof(PlayerChoiceContext) &&
            Calls(instructions, callIndex - 1, CardOwnerGetter))
        {
            action = GeneralCardMirrors.GeneralOwnerDrawOneOnPlay;
            return true;
        }

        // Typical four-argument tail after choiceContext and count have been pushed:
        //   ... count recipe ends here     // callIndex - 4
        //   load card                      // callIndex - 3
        //   callvirt CardModel.get_Owner   // callIndex - 2
        //   ldc.i4.0                       // callIndex - 1: fromHandDraw = false
        //   call CardPileCmd.Draw          // callIndex
        // The card load can vary, so the matcher anchors on the two stable instructions immediately before Draw.
        if (parameters.Length != 4 ||
            parameters[0].ParameterType != typeof(PlayerChoiceContext) ||
            parameters[1].ParameterType != typeof(decimal) ||
            !Calls(instructions, callIndex - 2, CardOwnerGetter) ||
            !HarmonyIl.LoadsInt32(instructions[callIndex - 1], 0))
        {
            return false;
        }

        // With the stable four-argument tail above, the instruction at -4 is also the end of every supported count
        // recipe: decimal.One, Cards.BaseValue, int-to-decimal Cards.IntValue, or the stored async variant.
        if (ReadDecimalConstant(instructions, callIndex - 4) == decimal.One)
        {
            action = GeneralCardMirrors.GeneralOwnerDrawOneOnPlay;
            return true;
        }

        if (LoadsCardsValue(instructions, callIndex - 4) ||
            LoadsStoredCardsValue(instructions, callIndex - 4))
        {
            // Both forms read the current Cards value. A fractional modded value can round up on draw
            // even when the original IntValue conversion would have truncated it.
            action = GeneralCardMirrors.GeneralOwnerDrawOnPlay;
            return true;
        }

        return false;
    }

    private static bool LoadsCardsValue(IReadOnlyList<CodeInstruction> instructions, int valueEndIndex)
    {
        // Cards.BaseValue, or Cards.IntValue followed by decimal.op_Implicit(int).
        var type = typeof(decimal);
        if (Calls(instructions, valueEndIndex, DecimalFromInt))
        {
            valueEndIndex--;
            type = typeof(int);
        }

        return ReadsCardsVar(instructions, valueEndIndex, type);
    }

    private static bool ReadsCardsVar(IReadOnlyList<CodeInstruction> instructions, int cursor, Type type) =>
        TryReadDynamicVarGetter(instructions, ref cursor, type, out var getter) && getter == CardsGetter;

    private static bool LoadsStoredCardsValue(IReadOnlyList<CodeInstruction> instructions, int valueEndIndex)
    {
        // Some async methods, such as Prepared.OnPlay, preserve the count in a generated state-machine field:
        //   call DynamicVarSet.get_Cards
        //   call DynamicVar.get_IntValue
        //   stfld int32 <...>count          // searched assignment
        //   ...
        //   ldfld int32 <...>count          // valueEndIndex - 1
        //   call decimal.op_Implicit(int)   // valueEndIndex
        // Match the same FieldInfo at both ends, then verify that the nearby assignment came from Cards.IntValue.
        if (!Calls(instructions, valueEndIndex, DecimalFromInt) || valueEndIndex < 1 ||
            instructions[valueEndIndex - 1].operand is not FieldInfo countField)
        {
            return false;
        }

        for (var i = valueEndIndex - 2; i >= Math.Max(2, valueEndIndex - 32); i--)
        {
            if (instructions[i].opcode == OpCodes.Stfld && Equals(instructions[i].operand, countField))
            {
                return ReadsCardsVar(instructions, i - 1, typeof(int));
            }
        }

        return false;
    }
}
