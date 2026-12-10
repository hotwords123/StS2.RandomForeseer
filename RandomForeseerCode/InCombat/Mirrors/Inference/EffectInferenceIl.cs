using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Inference;

internal abstract partial class EffectInferenceIl(HarmonyIlMethodBody body, Type modelType)
{
    private readonly MethodInfo _ownerGetter = AccessTools.PropertyGetter(modelType, "Owner");
    private readonly MethodInfo _dynamicVarsGetter = AccessTools.PropertyGetter(modelType, "DynamicVars");

    private static readonly MethodInfo PlayerCreatureGetter =
        AccessTools.PropertyGetter(typeof(Player), nameof(Player.Creature));
    private static readonly MethodInfo BaseValueGetter =
        AccessTools.PropertyGetter(typeof(DynamicVar), nameof(DynamicVar.BaseValue));
    private static readonly MethodInfo IntValueGetter =
        AccessTools.PropertyGetter(typeof(DynamicVar), nameof(DynamicVar.IntValue));
    protected static readonly MethodInfo DecimalFromInt = typeof(decimal).GetMethod("op_Implicit", [typeof(int)])!;

    protected HarmonyIlMethodBody Body { get; } = body;

    protected EffectControlFlow Flow => field ??= EffectControlFlow.Create(Body);

    protected IReadOnlyList<HarmonyAsyncAwaitSite> AwaitSites =>
        field ??= HarmonyAsyncIl.FindAwaitSites(Body.Instructions);

    // Read backwards through DynamicVarSet.get_<var> (or get_Item) and DynamicVar.get_BaseValue/get_IntValue.
    protected static bool TryReadDynamicVarGetter(
        IReadOnlyList<CodeInstruction> code,
        ref int cursor,
        Type valueType,
        out MethodInfo getter)
    {
        getter = null!;
        if (!TryReadCall(code, ref cursor, valueType == typeof(int) ? IntValueGetter : BaseValueGetter) ||
            cursor < 0 || !HarmonyIl.TryGetCalledMethod(code[cursor], out getter) ||
            getter.DeclaringType != typeof(DynamicVarSet) || !getter.IsSpecialName ||
            !getter.Name.StartsWith("get_", StringComparison.Ordinal) ||
            !typeof(DynamicVar).IsAssignableFrom(getter.ReturnType))
        {
            return false;
        }

        cursor--;
        return true;
    }

    protected bool TryReadReceiver(ref int cursor) =>
        TryReadInput(ref cursor, 0, "<>4__this");

    protected bool TryReadOwnerPlayer(ref int cursor) =>
        TryReadCall(Body.Instructions, ref cursor, _ownerGetter) && TryReadReceiver(ref cursor);

    protected bool TryReadOwnerCreature(ref int cursor) =>
        TryReadCall(Body.Instructions, ref cursor, PlayerCreatureGetter) && TryReadOwnerPlayer(ref cursor);

    protected bool TryReadDynamicVars(ref int cursor) =>
        TryReadCall(Body.Instructions, ref cursor, _dynamicVarsGetter) && TryReadReceiver(ref cursor);

    protected bool TryReadParameter(ref int cursor, int argument) =>
        TryReadInput(ref cursor, argument, Body.SourceMethod.GetParameters()[argument - 1].Name!);

    /// <summary>Consumes an original method input backwards, recognizing a direct argument load or its async
    /// state-machine capture, including a capture cached in a prologue local.</summary>
    private bool TryReadInput(ref int cursor, int argument, string captureName)
    {
        if (cursor < 0)
        {
            return false;
        }

        var code = Body.Instructions;
        if (!Body.IsAsyncStateMachineBody)
        {
            if (!LoadsArgument(code[cursor], argument) ||
                code.Any(instruction =>
                    instruction.opcode == OpCodes.Starg || instruction.opcode == OpCodes.Starg_S ||
                    instruction.opcode == OpCodes.Ldarga || instruction.opcode == OpCodes.Ldarga_S))
            {
                return false;
            }

            cursor--;
            return true;
        }

        var capture = AccessTools.DeclaredField(Body.BodyMethod.DeclaringType, captureName);
        if (capture is null || code.Any(instruction =>
            (instruction.opcode == OpCodes.Stfld || instruction.opcode == OpCodes.Ldflda) &&
            Equals(instruction.operand, capture)))
        {
            return false;
        }

        // Async inputs come from the state machine: ldarg.0; ldfld <capture>.
        if (cursor >= 1 && LoadsCapture(code[cursor], capture) && LoadsArgument(code[cursor - 1], 0))
        {
            cursor -= 2;
            return true;
        }

        if (!HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var local) ||
            !IsPrologueCaptureLocal(cursor, capture, local))
        {
            return false;
        }

        cursor--;
        return true;
    }

    // Verify the local loaded at this site still holds the input copied before async state dispatch.
    private bool IsPrologueCaptureLocal(int load, FieldInfo capture, int local)
    {
        var code = Body.Instructions;
        var start = 0;
        while (start < load && code[start].opcode == OpCodes.Nop)
        {
            start++;
        }

        // The release compiler stores the state in a local, then may copy captures before dispatch:
        //   ldarg.0; ldfld <>1__state; stloc state
        //   ldarg.0; ldfld <capture>; stloc cachedInput
        if (start + 2 >= load || !LoadsArgument(code[start], 0) ||
            code[start + 1].opcode != OpCodes.Ldfld ||
            code[start + 1].operand is not FieldInfo { Name: "<>1__state" } state ||
            state.DeclaringType != Body.BodyMethod.DeclaringType ||
            !HarmonyIl.TryGetLocalStoreIndex(code[start + 2], out var stateLocal) || stateLocal == local)
        {
            return false;
        }

        for (var i = start + 3; i + 2 < load; i += 3)
        {
            if (!LoadsArgument(code[i], 0) || code[i + 1].opcode != OpCodes.Ldfld ||
                code[i + 1].operand is not FieldInfo field || field.DeclaringType != capture.DeclaringType ||
                !HarmonyIl.TryGetLocalStoreIndex(code[i + 2], out var storedLocal))
            {
                break;
            }

            if (storedLocal == local)
            {
                return field == capture && !code.Skip(i + 3).Any(instruction =>
                    (HarmonyIl.TryGetLocalStoreIndex(instruction, out var index) && index == local) ||
                    TakesLocalAddress(instruction, local));
            }
        }

        return false;
    }

    /// <summary>Peels an int-to-decimal conversion from the end of an expression. On a match, moves the cursor
    /// to the integer producer and returns its type. Otherwise keeps the cursor and expected type.</summary>
    private static Type ReadValueType(IReadOnlyList<CodeInstruction> code, ref int cursor, Type type)
    {
        if (type != typeof(decimal) || cursor < 0)
        {
            return type;
        }

        var instruction = code[cursor];
        // Roslyn uses newobj decimal::.ctor(int32) for integer literals and op_Implicit for IntValue.
        if ((instruction.opcode == OpCodes.Newobj && instruction.operand is ConstructorInfo constructor &&
             constructor.DeclaringType == typeof(decimal) &&
             constructor.GetParameters() is [{ ParameterType: var constructorParameter }] &&
             constructorParameter == typeof(int)) ||
            Calls(code, cursor, DecimalFromInt))
        {
            cursor--;
            return typeof(int);
        }

        return type;
    }

    /// <summary>Returns the instruction index of the sole store to this local, or -1 if it has no unique
    /// store or its address is taken. An address could be used to write the local indirectly.</summary>
    protected static int FindLocalStore(IReadOnlyList<CodeInstruction> code, int local)
    {
        var store = -1;
        for (var i = 0; i < code.Count; i++)
        {
            var instruction = code[i];
            if (HarmonyIl.TryGetLocalStoreIndex(instruction, out var destination) && destination == local)
            {
                if (store >= 0)
                {
                    return -1;
                }

                store = i;
            }
            else if (TakesLocalAddress(instruction, local))
            {
                return -1;
            }
        }

        return store;
    }

    /// <summary>Finds the sole stfld for a local lifted into the async state machine. Returns -1 for an
    /// unrecognized field or when its uses include anything other than reads and a single direct store.</summary>
    protected int FindLiftedFieldStore(FieldInfo field, bool allowCompletionClear = false)
    {
        if (!Body.IsAsyncStateMachineBody || field.DeclaringType != Body.BodyMethod.DeclaringType ||
            !field.Name.StartsWith('<') || !field.Name.Contains(">5__", StringComparison.Ordinal))
        {
            return -1;
        }

        var code = Body.Instructions;
        var store = -1;
        for (var i = 0; i < code.Count; i++)
        {
            if (!Equals(code[i].operand, field) || code[i].opcode == OpCodes.Ldfld)
            {
                continue;
            }

            // Roslyn clears lifted references after setting the state machine to its terminal state.
            if (allowCompletionClear && code[i].opcode == OpCodes.Stfld && i >= 5 &&
                code[i - 1].opcode == OpCodes.Ldnull && LoadsArgument(code[i - 2], 0) &&
                code[i - 3].opcode == OpCodes.Stfld &&
                code[i - 3].operand is FieldInfo { Name: "<>1__state" } state &&
                state.DeclaringType == field.DeclaringType &&
                HarmonyIl.LoadsInt32(code[i - 4], -2) && LoadsArgument(code[i - 5], 0))
            {
                continue;
            }

            if (code[i].opcode != OpCodes.Stfld || store >= 0)
            {
                return -1;
            }

            store = i;
        }

        return store;
    }

    protected static decimal? ReadDecimalConstant(IReadOnlyList<CodeInstruction> code, int index)
    {
        if (index < 0 || code[index].opcode != OpCodes.Ldsfld ||
            code[index].operand is not FieldInfo field || field.DeclaringType != typeof(decimal))
        {
            return null;
        }

        return field.Name switch
        {
            nameof(decimal.Zero) => decimal.Zero,
            nameof(decimal.One) => decimal.One,
            nameof(decimal.MinusOne) => decimal.MinusOne,
            _ => null
        };
    }

    protected static bool Calls(IReadOnlyList<CodeInstruction> code, int index, MethodInfo expectedMethod) =>
        index >= 0 && HarmonyIl.TryGetCalledMethod(code[index], out var method) && method == expectedMethod;

    protected static bool TryReadCall(IReadOnlyList<CodeInstruction> code, ref int cursor, MethodInfo expectedMethod)
    {
        if (!Calls(code, cursor, expectedMethod))
        {
            return false;
        }

        cursor--;
        return true;
    }

    private static bool TakesLocalAddress(CodeInstruction instruction, int local)
    {
        return (instruction.opcode == OpCodes.Ldloca || instruction.opcode == OpCodes.Ldloca_S) &&
            (instruction.operand is LocalVariableInfo info ? info.LocalIndex : instruction.LocalIndex()) == local;
    }

    private static bool LoadsCapture(CodeInstruction instruction, FieldInfo capture)
    {
        return instruction.opcode == OpCodes.Ldfld && Equals(instruction.operand, capture);
    }

    protected static bool LoadsArgument(CodeInstruction instruction, int index)
    {
        return HarmonyIl.TryGetArgumentIndex(instruction, out var actualIndex) && actualIndex == index;
    }

    protected static bool BranchesTo(IReadOnlyList<CodeInstruction> code, int branch, int target)
    {
        return target < code.Count && code[branch].operand is Label label && code[target].labels.Contains(label);
    }

    protected bool DiscardsCommandResult(int call)
    {
        var code = Body.Instructions;
        var next = call + 1;
        if (next >= code.Count)
        {
            return false;
        }

        if (!Body.IsAsyncStateMachineBody)
        {
            // A synchronous override can return the command's Task<T> as its own non-generic Task.
            return code[next].opcode == OpCodes.Ret;
        }

        // Statement-form awaits finish with GetResult(); pop. A card like ShowOff instead keeps the returned power.
        return AwaitSites.Any(site =>
            site.AwaitableProducerIndex == call && site.GetAwaiterIndex == next &&
            site.GetResultIndex + 1 < code.Count && code[site.GetResultIndex + 1].opcode == OpCodes.Pop);
    }

    protected static bool IsStraightLine(IReadOnlyList<CodeInstruction> code, int start, int end)
    {
        // An interior label could carry an operand produced by a different arm of a conditional expression.
        for (var i = start; i <= end; i++)
        {
            if ((i > start && code[i].labels.Count != 0) || IsBlockTerminator(code[i].opcode))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsBlockTerminator(OpCode opcode) =>
        opcode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch or FlowControl.Return or FlowControl.Throw;
}
