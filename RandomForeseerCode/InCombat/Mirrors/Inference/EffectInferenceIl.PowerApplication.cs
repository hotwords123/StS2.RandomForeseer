using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Inference;

internal abstract partial class EffectInferenceIl
{
    private static readonly MethodInfo ApplyToCreature = GetApplyDefinition(typeof(Creature));
    private static readonly MethodInfo ApplyToCreatures = GetApplyDefinition(typeof(IEnumerable<Creature>));

    protected static readonly MethodInfo HittableEnemiesGetter =
        AccessTools.PropertyGetter(typeof(ICombatState), nameof(ICombatState.HittableEnemies));

    protected IReadOnlyList<HarmonyAsyncAwaitSite> AwaitSites =>
        field ??= HarmonyAsyncIl.FindAwaitSites(Body.Instructions);

    private static MethodInfo GetApplyDefinition(Type targetType) =>
        typeof(PowerCmd).GetMethod(
            nameof(PowerCmd.Apply),
            1,
            [typeof(PlayerChoiceContext), targetType, typeof(decimal), typeof(Creature), typeof(CardModel), typeof(bool)])!;

    protected static bool TryGetPowerApplication(
        MethodInfo method,
        [NotNullWhen(true)] out Type? powerType,
        out bool multipleTargets)
    {
        powerType = null;
        multipleTargets = false;
        if (!method.IsGenericMethod)
        {
            return false;
        }

        var definition = method.GetGenericMethodDefinition();
        multipleTargets = definition == ApplyToCreatures;
        if (!multipleTargets && definition != ApplyToCreature)
        {
            return false;
        }

        var type = method.GetGenericArguments()[0];
        if (type.IsAbstract || type.ContainsGenericParameters)
        {
            return false;
        }

        powerType = type;
        return true;
    }

    protected static bool HasSupportedArgumentFlow(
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

    protected bool DiscardsPowerResult(int call)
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
}
