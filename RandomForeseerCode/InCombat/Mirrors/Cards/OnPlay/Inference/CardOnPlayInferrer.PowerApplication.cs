using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo ApplyToCreature = GetApplyDefinition(typeof(Creature));
    private static readonly MethodInfo ApplyToCreatures = GetApplyDefinition(typeof(IEnumerable<Creature>));

    private static readonly MethodInfo CardCombatStateGetter =
        AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.CombatState));
    private static readonly MethodInfo HittableEnemiesGetter =
        AccessTools.PropertyGetter(typeof(ICombatState), nameof(ICombatState.HittableEnemies));
    private static readonly MethodInfo CardPlayTargetGetter =
        AccessTools.PropertyGetter(typeof(CardPlay), nameof(CardPlay.Target));

    private IReadOnlyList<HarmonyAsyncAwaitSite>? _awaitSites;

    private static MethodInfo GetApplyDefinition(Type targetType) =>
        typeof(PowerCmd).GetMethod(
            nameof(PowerCmd.Apply),
            1,
            [typeof(PlayerChoiceContext), targetType, typeof(decimal), typeof(Creature), typeof(CardModel), typeof(bool)])!;

    internal bool TryMatchPowerApplication(
        int index,
        MethodInfo method,
        [NotNullWhen(true)] out PowerApplicationRecipe? recipe)
    {
        recipe = null;
        if (!method.IsGenericMethod)
        {
            return false;
        }

        var definition = method.GetGenericMethodDefinition();
        var multipleTargets = definition == ApplyToCreatures;
        if (!multipleTargets && definition != ApplyToCreature)
        {
            return false;
        }

        var powerType = method.GetGenericArguments()[0];
        if (powerType.IsAbstract || powerType.ContainsGenericParameters)
        {
            return false;
        }

        var code = body.Instructions;
        var cursor = index - 1;
        // The supported argument tail is: choiceContext; target(s); amount; this.Owner.Creature; this; false.
        // Walk backwards through each expression so the receiver and input loads are checked along with their getters.
        if (cursor < 0 || !HarmonyIl.LoadsInt32(code[cursor], 0))
        {
            return false;
        }

        cursor--;
        if (!TryReadCard(ref cursor) ||
            !TryReadOwner(ref cursor) ||
            !TryReadPowerAmount(ref cursor, out var amount, out var captureIndex) ||
            !TryReadTarget(ref cursor, multipleTargets, out var target, out var nullableGetter) ||
            !TryReadParameter(ref cursor, 1) ||
            !HasSupportedArgumentFlow(code, cursor + 1, index, nullableGetter) ||
            !DiscardsPowerResult(index))
        {
            return false;
        }

        recipe = new PowerApplicationRecipe(powerType, target, amount, captureIndex);
        return true;
    }

    private bool TryReadTarget(
        ref int cursor,
        bool multipleTargets,
        out PowerTarget target,
        out int nullableGetter)
    {
        nullableGetter = -1;
        if (multipleTargets)
        {
            target = PowerTarget.HittableEnemies;
            var code = body.Instructions;
            var getter = cursor;
            if (!TryReadCall(code, ref cursor, HittableEnemiesGetter))
            {
                return false;
            }

            // CombatState?.HittableEnemies lowers to:
            //   load combat state; dup; brtrue getter; pop; ldnull; br join
            //   getter: callvirt get_HittableEnemies
            //   join: load amount
            if (getter >= 5 && code[getter - 5].opcode == OpCodes.Dup &&
                (code[getter - 4].opcode == OpCodes.Brtrue || code[getter - 4].opcode == OpCodes.Brtrue_S) &&
                BranchesTo(code, getter - 4, getter) &&
                code[getter - 3].opcode == OpCodes.Pop && code[getter - 2].opcode == OpCodes.Ldnull &&
                (code[getter - 1].opcode == OpCodes.Br || code[getter - 1].opcode == OpCodes.Br_S) &&
                BranchesTo(code, getter - 1, getter + 1))
            {
                cursor -= 5;
                nullableGetter = getter;
            }

            return TryReadCall(code, ref cursor, CardCombatStateGetter) && TryReadCard(ref cursor);
        }

        if (TryReadCall(body.Instructions, ref cursor, CardPlayTargetGetter))
        {
            target = PowerTarget.Selected;
            return TryReadParameter(ref cursor, 2);
        }

        target = PowerTarget.Owner;
        return TryReadOwner(ref cursor);
    }

    private static bool HasSupportedArgumentFlow(
        IReadOnlyList<CodeInstruction> code,
        int start,
        int call,
        int nullableGetter)
    {
        // The first argument can be a join point. Entering any later instruction could mix in a
        // value from a different expression. Only allow the two internal null-check branches.
        for (var i = start + 1; i <= call; i++)
        {
            if (code[i].blocks.Count > 0 ||
                (code[i].labels.Count > 0 && (nullableGetter < 0 || (i != nullableGetter && i != nullableGetter + 1))) ||
                ((code[i].opcode.FlowControl is FlowControl.Branch or FlowControl.Cond_Branch) &&
                 (nullableGetter < 0 || (i != nullableGetter - 4 && i != nullableGetter - 1))))
            {
                return false;
            }
        }

        if (nullableGetter < 0)
        {
            return true;
        }

        var getterLabels = code[nullableGetter].labels;
        var joinLabels = code[nullableGetter + 1].labels;
        for (var i = 0; i < code.Count; i++)
        {
            if (i == nullableGetter - 4 || i == nullableGetter - 1)
            {
                continue;
            }

            if ((code[i].operand is Label label && (getterLabels.Contains(label) || joinLabels.Contains(label))) ||
                (code[i].operand is Label[] labels &&
                 labels.Any(destination => getterLabels.Contains(destination) || joinLabels.Contains(destination))))
            {
                return false;
            }
        }

        return true;
    }

    private bool DiscardsPowerResult(int call)
    {
        var code = body.Instructions;
        var next = call + 1;
        if (next >= code.Count)
        {
            return false;
        }

        if (!body.IsAsyncStateMachineBody)
        {
            // A synchronous OnPlay can return the command's Task<T> as its own non-generic Task.
            return code[next].opcode == OpCodes.Ret;
        }

        // Statement-form awaits finish with GetResult(); pop. A card like ShowOff instead keeps the returned power.
        _awaitSites ??= HarmonyAsyncIl.FindAwaitSites(code);
        return _awaitSites.Any(site =>
            site.AwaitableProducerIndex == call && site.GetAwaiterIndex == next &&
            site.GetResultIndex + 1 < code.Count && code[site.GetResultIndex + 1].opcode == OpCodes.Pop);
    }
}
