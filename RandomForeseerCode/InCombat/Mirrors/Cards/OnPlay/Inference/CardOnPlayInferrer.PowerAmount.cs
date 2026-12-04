using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo DecimalNegate =
        typeof(decimal).GetMethod("op_UnaryNegation", [typeof(decimal)])!;

    /// <summary>
    /// Reads the amount expression backwards. A capture index identifies the original store, which the caller
    /// must verify runs before the application and use as the snapshot point.
    /// </summary>
    private bool TryReadPowerAmount(
        ref int cursor,
        out PowerAmount amount,
        out int captureIndex)
    {
        var code = body.Instructions;
        var valueEnd = cursor;
        var type = ReadValueType(code, ref valueEnd, typeof(decimal));
        var load = valueEnd;
        captureIndex = -1;

        if (TryReadLiteralOrDynamicVar(ref load, type, out amount))
        {
            cursor = load;
            return true;
        }

        load = valueEnd;
        if (load < 0)
        {
            return false;
        }

        var beforeLoad = load - 1;
        var isLiftedField = false;
        if (HarmonyIl.TryGetLocalLoadIndex(code[load], out var local) &&
            body.BodyMethod.GetMethodBody()?.LocalVariables[local].LocalType == type)
        {
            captureIndex = FindLocalStore(code, local);
            // A regular local only survives within the same invocation of MoveNext. A branch or a second
            // entry between its store and load would need a separate proof of that lifetime.
            if (captureIndex < 0 || captureIndex >= load || !IsStraightLine(code, captureIndex, load))
            {
                return false;
            }
        }
        else if (code[load].opcode == OpCodes.Ldfld && code[load].operand is FieldInfo field &&
                 field.FieldType == type && load > 0 && LoadsArgument(code[load - 1], 0))
        {
            beforeLoad--;
            captureIndex = FindLiftedFieldStore(field);
            isLiftedField = true;
            if (captureIndex < 0 || captureIndex >= load)
            {
                return false;
            }
        }
        else
        {
            return false;
        }

        var value = captureIndex - 1;
        type = ReadValueType(code, ref value, type);
        if (!TryReadLiteralOrDynamicVar(ref value, type, out amount))
        {
            return false;
        }

        // A lifted store also consumes the state machine receiver underneath the value.
        if (isLiftedField)
        {
            if (value < 0 || !LoadsArgument(code[value], 0))
            {
                return false;
            }

            value--;
        }

        if (!IsStraightLine(code, value + 1, captureIndex))
        {
            return false;
        }

        cursor = beforeLoad;
        return true;
    }

    private bool TryReadLiteralOrDynamicVar(
        ref int cursor,
        Type type,
        out PowerAmount amount)
    {
        var code = body.Instructions;
        amount = default;
        if (cursor < 0)
        {
            return false;
        }

        if (type == typeof(int) && HarmonyIl.TryGetInt32(code[cursor], out var count))
        {
            amount = new(count);
            cursor--;
            return true;
        }

        if (type == typeof(decimal) && ReadDecimalConstant(code, cursor) is { } constant)
        {
            amount = new(constant);
            cursor--;
            return true;
        }

        // -DynamicVars[key].BaseValue ends with get_BaseValue; call decimal.op_UnaryNegation(decimal).
        var negate = type == typeof(decimal) && TryReadCall(code, ref cursor, DecimalNegate);
        if (!TryReadDynamicVarGetter(code, ref cursor, type, out var varGetter) || cursor < 0)
        {
            return false;
        }

        Func<DynamicVarSet, DynamicVar> readVar;
        if (varGetter.Name == "get_Item" && varGetter.GetParameters() is [{ ParameterType: var parameter }] &&
            parameter == typeof(string) && code[cursor].opcode == OpCodes.Ldstr && code[cursor].operand is string key)
        {
            readVar = vars => vars[key];
            cursor--;
        }
        else if (varGetter.GetParameters().Length == 0)
        {
            readVar = varGetter.CreateDelegate<Func<DynamicVarSet, DynamicVar>>();
        }
        else
        {
            return false;
        }

        if (cursor < 0 || !HarmonyIl.TryGetCalledMethod(code[cursor--], out var setGetter) ||
            setGetter.DeclaringType != typeof(CardModel) || setGetter.Name != $"get_{nameof(CardModel.DynamicVars)}" ||
            !TryReadCard(ref cursor))
        {
            return false;
        }

        if (negate)
        {
            amount = new(card => -readVar(card.DynamicVars).BaseValue);
        }
        else
        {
            amount = type == typeof(int)
                ? new(card => readVar(card.DynamicVars).IntValue)
                : new(card => readVar(card.DynamicVars).BaseValue);
        }

        return true;
    }
}
