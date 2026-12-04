using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

/// <summary>
/// Models normal control flow for one complete OnPlay invocation, including continuations
/// that the compiler puts in separate invocations of the async state machine's MoveNext.
/// </summary>
internal sealed class OnPlayControlFlow
{
    private static readonly OnPlayControlFlow Unsupported = new([], [], [], -1);

    // Queries use original IL instruction indices. Edges, exits and entry all use basic block indices.
    // Instructions in one block execute in sequence and therefore share a visit count.
    private readonly IReadOnlyList<int> _instructionBlocks;
    private readonly int[][] _successors;
    private readonly HashSet<int> _normalExits;
    private readonly int _entryBlock;

    private OnPlayControlFlow(
        IReadOnlyList<int> instructionBlocks,
        int[][] successors,
        HashSet<int> normalExits,
        int entryBlock)
    {
        _instructionBlocks = instructionBlocks;
        _successors = successors;
        _normalExits = normalExits;
        _entryBlock = entryBlock;
    }

    /// <summary>
    /// Builds the graph once for all candidate call sites in this method. If a branch target
    /// or await cannot be modeled, all queries on the returned graph yield false.
    /// </summary>
    public static OnPlayControlFlow Create(HarmonyIlMethodBody body)
    {
        var graph = HarmonyIlControlFlowGraph.Build(body);
        if (!graph.IsComplete || graph.Blocks.Count == 0)
        {
            return Unsupported;
        }

        var code = body.Instructions;
        var successors = graph.Blocks
            .Select(block => block.OutgoingEdges.Select(edge => edge.TargetBlockIndex).Distinct().ToArray())
            .ToArray();

        // Assume calls return normally. The CFG follows leave to its continuation and has no
        // exception edges into catch/finally handlers. Effects reached only there are not inferred.
        if (!body.IsAsyncStateMachineBody)
        {
            var returns = graph.Blocks
                .Where(block => code[block.EndInstructionIndexExclusive - 1].opcode == OpCodes.Ret)
                .Select(block => block.Index)
                .ToHashSet();
            return new(graph.InstructionBlockIndexes, successors, returns, 0);
        }

        var methodBuilder = typeof(AsyncTaskMethodBuilder);
        // MoveNext returns both when it suspends and when it finishes. Only builder.SetResult()
        // completes OnPlay normally. Each builder.Await[Unsafe]OnCompleted must have a resume edge.
        HashSet<int> normalExits = [];
        HashSet<int> suspendCalls = [];
        for (var i = 0; i < code.Count; i++)
        {
            if (!HarmonyIl.TryGetCalledMethod(code[i], out var method) || method.DeclaringType != methodBuilder)
            {
                continue;
            }

            switch (method.Name)
            {
                case nameof(AsyncTaskMethodBuilder.SetResult):
                    normalExits.Add(graph.InstructionBlockIndexes[i]);
                    break;

                case nameof(AsyncTaskMethodBuilder.AwaitOnCompleted):
                case nameof(AsyncTaskMethodBuilder.AwaitUnsafeOnCompleted):
                    suspendCalls.Add(i);
                    break;
            }
        }

        var entryBlock = 0;
        if (normalExits.Count != 1 ||
            (suspendCalls.Count > 0 && !TryConnectAwaits(graph, suspendCalls, successors, out entryBlock)))
        {
            return Unsupported;
        }

        return new(graph.InstructionBlockIndexes, successors, normalExits, entryBlock);
    }

    /// <summary>Whether every normally completing path visits this call site exactly once.</summary>
    public bool ExecutesOnce(int instructionIndex)
    {
        if ((uint)instructionIndex >= (uint)_instructionBlocks.Count)
        {
            return false;
        }

        var candidate = _instructionBlocks[instructionIndex];
        var reachesNormalExit = false;
        // Follow each (block, count) pair once. At a normal exit, 0 means a branch can skip
        // the call, and 2 means it can repeat. Saturating at 2 also bounds the search in loops.
        Stack<(int Block, int Visits)> pending = new();
        HashSet<(int Block, int Visits)> visited = [];
        pending.Push((_entryBlock, _entryBlock == candidate ? 1 : 0));
        while (pending.TryPop(out var path))
        {
            if (!visited.Add(path))
            {
                continue;
            }

            if (_normalExits.Contains(path.Block))
            {
                if (path.Visits != 1)
                {
                    return false;
                }

                reachesNormalExit = true;
                continue;
            }

            foreach (var successor in _successors[path.Block])
            {
                pending.Push((successor, successor == candidate ? Math.Min(2, path.Visits + 1) : path.Visits));
            }
        }

        return reachesNormalExit;
    }

    // Recover the logical entry and continuation labels from the compiler's shared entry dispatcher.
    private static bool TryConnectAwaits(
        HarmonyIlControlFlowGraph graph,
        HashSet<int> suspendCalls,
        int[][] successors,
        out int entryBlock)
    {
        var code = graph.MethodBody.Instructions;
        var stateMachine = graph.MethodBody.BodyMethod.DeclaringType;
        var blocks = graph.InstructionBlockIndexes;
        var start = 0;
        entryBlock = -1;
        while (start < code.Count && code[start].opcode == OpCodes.Nop)
        {
            start++;
        }

        // ldarg.0; ldfld int32 <>1__state; stloc state
        if (start + 2 >= code.Count || code[start].opcode != OpCodes.Ldarg_0 ||
            code[start + 1].opcode != OpCodes.Ldfld ||
            code[start + 1].operand is not FieldInfo { Name: "<>1__state" } stateField ||
            stateField.DeclaringType != stateMachine || stateField.FieldType != typeof(int) ||
            !HarmonyIl.TryGetLocalStoreIndex(code[start + 2], out var stateLocal))
        {
            return false;
        }

        // Optional capture copies before dispatch, e.g. ldarg.0; ldfld <>4__this; stloc card.
        start += 3;
        while (start + 2 < code.Count && code[start].opcode == OpCodes.Ldarg_0 &&
               code[start + 1].opcode == OpCodes.Ldfld &&
               code[start + 1].operand is FieldInfo capture && capture.DeclaringType == stateMachine &&
               HarmonyIl.TryGetLocalStoreIndex(code[start + 2], out var captureLocal) && captureLocal != stateLocal)
        {
            start += 3;
        }

        var targets = new Dictionary<Label, int>();
        for (var i = 0; i < code.Count; i++)
        {
            foreach (var label in code[i].labels)
            {
                targets[label] = i;
            }
        }

        var initial = FollowDispatch(code, targets, start, stateLocal, -1);
        if (initial < 0)
        {
            return false;
        }

        entryBlock = blocks[initial];
        HashSet<int> states = [];
        foreach (var awaitSite in HarmonyAsyncIl.FindAwaitSites(code))
        {
            if (awaitSite.AwaitOnCompletedIndex is not { } suspendCall || !suspendCalls.Remove(suspendCall) ||
                awaitSite.SuspendedState is not { } state || !states.Add(state))
            {
                return false;
            }

            var resume = FollowDispatch(code, targets, start, stateLocal, state);
            if (resume < 0 || blocks[resume] == entryBlock ||
                !TryConnectAwait(graph, awaitSite, targets, stateField, state, suspendCall, resume, successors))
            {
                return false;
            }
        }

        return suspendCalls.Count == 0;
    }

    // For each "await task" there are two routes to the same GetResult():
    //   awaiter = task.GetAwaiter()
    //   if (awaiter.IsCompleted) goto result
    //   this.state = N; this.savedAwaiter = awaiter
    //   builder.AwaitUnsafeOnCompleted(...); leave returnFromMoveNext
    // resumeN:
    //   awaiter = this.savedAwaiter; ...              // restore locals / reset state
    // result:
    //   awaiter.GetResult()
    // RitsuLib locates the await-related calls. Match the branch targets, state number,
    // saved field and restored local before replacing the scheduling exit with an edge to resumeN.
    private static bool TryConnectAwait(
        HarmonyIlControlFlowGraph graph,
        HarmonyAsyncAwaitSite site,
        Dictionary<Label, int> targets,
        FieldInfo stateField,
        int state,
        int suspendCall,
        int resume,
        int[][] successors)
    {
        var code = graph.MethodBody.Instructions;
        var blocks = graph.InstructionBlockIndexes;
        var resultBlock = blocks[site.GetResultIndex];
        var suspendBlock = graph.Blocks[blocks[suspendCall]];

        // call GetAwaiter; stloc awaiter; ldloca awaiter; call get_IsCompleted
        // brtrue result   (fall through to suspend), or brfalse suspend (fall through to result)
        var branchIndex = site.IsCompletedIndex + 1;
        if (branchIndex + 1 >= code.Count || code[branchIndex].operand is not Label label ||
            !TryGetBooleanBranch(code[branchIndex].opcode, out var branchWhenTrue) ||
            blocks[site.GetAwaiterIndex] != blocks[branchIndex] ||
            blocks[branchWhenTrue ? targets[label] : branchIndex + 1] != resultBlock ||
            blocks[branchWhenTrue ? branchIndex + 1 : targets[label]] != suspendBlock.Index)
        {
            return false;
        }

        // resume: ldarg.0; ldfld savedAwaiter; stloc awaiter; ... (clear field and reset state)
        // Its sole successor is the same result block reached by the completed path:
        // result: ldloca awaiter; call GetResult
        if (resume + 2 >= code.Count || code[resume].opcode != OpCodes.Ldarg_0 ||
            code[resume + 1].opcode != OpCodes.Ldfld ||
            code[resume + 1].operand is not FieldInfo awaiterField || awaiterField.FieldType != site.AwaiterType ||
            !HarmonyIl.TryGetLocalStore(code[resume + 2], out var resumeLocal) ||
            !resumeLocal.IsSameLocal(site.AwaiterLocal) ||
            successors[blocks[resume]] is not [var continuation] || continuation != resultBlock)
        {
            return false;
        }

        var savedState = false;
        var savedAwaiter = false;
        for (var i = suspendBlock.StartInstructionIndex + 2; i < suspendCall; i++)
        {
            if (code[i].opcode != OpCodes.Stfld)
            {
                continue;
            }

            if (Equals(code[i].operand, stateField))
            {
                // ldarg.0; ldc.i4 N; [dup; stloc stateLocal]; stfld <>1__state
                var constant = i - 1;
                if (i >= suspendBlock.StartInstructionIndex + 4 && code[i - 2].opcode == OpCodes.Dup &&
                    HarmonyIl.TryGetLocalStoreIndex(code[i - 1], out _))
                {
                    constant = i - 3;
                }

                savedState = code[constant - 1].opcode == OpCodes.Ldarg_0 &&
                             HarmonyIl.LoadsInt32(code[constant], state);
            }
            else if (Equals(code[i].operand, awaiterField))
            {
                // ldarg.0; ldloc awaiter; stfld savedAwaiter  (the field restored at resume)
                savedAwaiter = code[i - 2].opcode == OpCodes.Ldarg_0 &&
                               HarmonyIl.TryGetLocalLoad(code[i - 1], out var suspendedLocal) &&
                               suspendedLocal.IsSameLocal(site.AwaiterLocal);
            }
        }

        if (!savedState || !savedAwaiter ||
            suspendBlock.OutgoingEdges is not [{ Kind: HarmonyIlFlowEdgeKind.Leave } leave])
        {
            return false;
        }

        // leave returnFromMoveNext -> returnFromMoveNext: [nop ...] ret
        var returnBlock = graph.Blocks[leave.TargetBlockIndex];
        for (var i = returnBlock.StartInstructionIndex; i < returnBlock.EndInstructionIndexExclusive; i++)
        {
            var expected = i == returnBlock.EndInstructionIndexExclusive - 1 ? OpCodes.Ret : OpCodes.Nop;
            if (code[i].opcode != expected)
            {
                return false;
            }
        }

        // A scheduling return continues at its own resume label when MoveNext is called again.
        successors[suspendBlock.Index] = [blocks[resume]];
        return true;
    }

    // Evaluate the entry dispatch for a known state. Stop at the selected method body or resume prologue;
    // gameplay conditions there remain ordinary graph edges for ExecutesOnce to explore.
    private static int FollowDispatch(
        IReadOnlyList<CodeInstruction> code,
        Dictionary<Label, int> targets,
        int index,
        int stateLocal,
        int state)
    {
        HashSet<int> visited = [];
        while ((uint)index < (uint)code.Count && visited.Add(index))
        {
            var current = code[index];
            if (current.opcode == OpCodes.Nop)
            {
                index++;
                continue;
            }

            if ((current.opcode == OpCodes.Br || current.opcode == OpCodes.Br_S) && current.operand is Label jump)
            {
                index = targets[jump];
                continue;
            }

            if (index + 1 >= code.Count || !HarmonyIl.TryGetLocalLoadIndex(current, out var local) ||
                local != stateLocal)
            {
                return index;
            }

            var branch = code[index + 1];
            if (branch.opcode == OpCodes.Switch && branch.operand is Label[] destinations)
            {
                // ldloc state; switch (resume0, resume1, ...)
                // State N selects entry N. Initial state -1 falls through.
                index = (uint)state < (uint)destinations.Length ? targets[destinations[state]] : index + 2;
            }
            else if (branch.operand is Label target && TryGetBooleanBranch(branch.opcode, out var branchWhenTrue))
            {
                // ldloc state; brfalse.s resume0       // state 0 resumes the first await
                // Other states fall through to the next test or the initial body. brtrue reverses the test.
                index = (state != 0) == branchWhenTrue ? targets[target] : index + 2;
            }
            else if (index + 2 < code.Count && HarmonyIl.TryGetInt32(branch, out var value) &&
                     code[index + 2].operand is Label comparison && IsEqualityBranch(code[index + 2].opcode))
            {
                // ldloc state; ldc.i4.1; beq.s resume1  // next test in a short dispatch chain
                // The constant identifies the state. bne.un branches on a mismatch.
                var equal = code[index + 2].opcode == OpCodes.Beq || code[index + 2].opcode == OpCodes.Beq_S;
                index = (state == value) == equal ? targets[comparison] : index + 3;
            }
            else if (index + 4 < code.Count && HarmonyIl.TryGetInt32(branch, out var firstState) &&
                     code[index + 2].opcode == OpCodes.Sub && HarmonyIl.TryGetInt32(code[index + 3], out var span) &&
                     (code[index + 4].opcode == OpCodes.Ble_Un || code[index + 4].opcode == OpCodes.Ble_Un_S) &&
                     code[index + 4].operand is Label rangeTarget)
            {
                // ldloc state; ldc.i4 firstState; sub; ldc.i4 span; ble.un[.s] nestedDispatch
                // Misery uses firstState = 1 and span = 1 to route states 1 and 2 into its nested loops.
                // IL sub wraps at 32 bits, so the initial state -1 falls outside this unsigned range.
                var inRange = unchecked((uint)(state - firstState)) <= unchecked((uint)span);
                index = inRange ? targets[rangeTarget] : index + 5;
            }
            else
            {
                return index;
            }
        }

        return -1;
    }

    private static bool TryGetBooleanBranch(OpCode opcode, out bool branchWhenTrue)
    {
        branchWhenTrue = opcode == OpCodes.Brtrue || opcode == OpCodes.Brtrue_S;
        return branchWhenTrue || opcode == OpCodes.Brfalse || opcode == OpCodes.Brfalse_S;
    }

    private static bool IsEqualityBranch(OpCode opcode)
    {
        return opcode == OpCodes.Beq || opcode == OpCodes.Beq_S ||
               opcode == OpCodes.Bne_Un || opcode == OpCodes.Bne_Un_S;
    }
}
