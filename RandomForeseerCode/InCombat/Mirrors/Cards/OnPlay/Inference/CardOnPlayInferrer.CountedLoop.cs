using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo DecimalLessThan = typeof(decimal).GetMethod("op_LessThan")!;

    // for (int i = 0; i < bound; i++) { ... call ... }
    // The initial branch jumps over the body to the comparison, which branches back to the body.
    private bool TryMatchCountedLoop(int call, [NotNullWhen(true)] out Func<CardModel, int>? iterations)
    {
        iterations = null;
        var code = Body.Instructions;
        for (var end = call + 1; end < code.Count; end++)
        {
            var branch = code[end].opcode;
            var cursor = end - 1;
            Type boundType;
            if (branch == OpCodes.Blt || branch == OpCodes.Blt_S)
            {
                boundType = typeof(int);
            }
            else if ((branch == OpCodes.Brtrue || branch == OpCodes.Brtrue_S) &&
                     TryReadCall(code, ref cursor, DecimalLessThan))
            {
                boundType = typeof(decimal);
            }
            else
            {
                continue;
            }

            if (!TryReadLoopBound(ref cursor, boundType, out iterations) ||
                (boundType == typeof(decimal) && !TryReadCall(code, ref cursor, DecimalFromInt)))
            {
                continue;
            }

            var body = call;
            while (body >= 3 && !BranchesTo(code, end, body))
            {
                body--;
            }

            if (body < 3 || cursor <= call)
            {
                continue;
            }

            var condition = code[cursor].opcode == OpCodes.Ldfld ? cursor - 1 : cursor;
            return (code[body - 1].opcode == OpCodes.Br || code[body - 1].opcode == OpCodes.Br_S) &&
                   BranchesTo(code, body - 1, condition) &&
                   HarmonyIl.LoadsInt32(code[body - 3], 0) &&
                   MatchesUnitIncrement(body, condition) &&
                   Flow.ExecutesOnce(body - 2) &&
                   IsUnconditionalBody(body, condition);
        }

        return false;
    }

    private bool MatchesUnitIncrement(int body, int condition)
    {
        var code = Body.Instructions;
        if (condition - body < 4 ||
            code[condition - 2].opcode != OpCodes.Add ||
            !HarmonyIl.LoadsInt32(code[condition - 3], 1))
        {
            return false;
        }

        var initial = code[body - 2];
        var increment = code[condition - 1];
        if (HarmonyIl.TryGetLocalLoadIndex(code[condition], out var local))
        {
            return HarmonyIl.TryGetLocalStoreIndex(initial, out var start) && start == local &&
                   HarmonyIl.TryGetLocalLoadIndex(code[condition - 4], out var previous) && previous == local &&
                   HarmonyIl.TryGetLocalStoreIndex(increment, out var next) && next == local;
        }

        // Across awaits Roslyn lifts i into a field. Match the zero store, +1 store and
        // comparison on that field without depending on how the old value is spilled.
        return code[condition + 1].opcode == OpCodes.Ldfld &&
               code[condition + 1].operand is FieldInfo field && field.DeclaringType == Body.BodyMethod.DeclaringType &&
               initial.opcode == OpCodes.Stfld && Equals(initial.operand, field) &&
               increment.opcode == OpCodes.Stfld && Equals(increment.operand, field);
    }

    private bool IsUnconditionalBody(int body, int condition)
    {
        // Flow has already validated suspension and resumption. Ignore those compiler branches
        // while rejecting gameplay branches such as continue, break or a conditional generation.
        var code = Body.Instructions;
        foreach (var site in AwaitSites)
        {
            if (site.GetAwaiterIndex < body || site.GetResultIndex >= condition)
            {
                continue;
            }

            if (!IsStraightLine(code, body, site.GetAwaiterIndex))
            {
                return false;
            }

            body = site.GetResultIndex;
        }

        return IsStraightLine(code, body, condition - 1);
    }

    private bool TryReadLoopBound(
        ref int cursor,
        Type boundType,
        [NotNullWhen(true)] out Func<CardModel, int>? iterations)
    {
        iterations = null;
        var code = Body.Instructions;
        if (boundType == typeof(int) && cursor >= 0 && HarmonyIl.TryGetInt32(code[cursor], out var constant))
        {
            iterations = _ => constant;
            cursor--;
            return true;
        }

        if (!TryReadDynamicVarGetter(code, ref cursor, boundType, out var getter))
        {
            return false;
        }

        // Comparing an integer counter with BaseValue rounds a fractional bound up.
        if (getter == CardsGetter)
        {
            iterations = boundType == typeof(decimal)
                ? static card => (int)decimal.Ceiling(card.DynamicVars.Cards.BaseValue)
                : static card => card.DynamicVars.Cards.IntValue;
        }
        else if (getter.Name == "get_Item" && cursor >= 0 &&
                 code[cursor].opcode == OpCodes.Ldstr && code[cursor].operand is string key)
        {
            cursor--;
            iterations = boundType == typeof(decimal)
                ? card => (int)decimal.Ceiling(card.DynamicVars[key].BaseValue)
                : card => card.DynamicVars[key].IntValue;
        }
        else
        {
            return false;
        }

        return TryReadDynamicVars(ref cursor);
    }
}
