using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo CardCombatStateGetter =
        AccessTools.PropertyGetter(typeof(CardModel), nameof(CardModel.CombatState));
    private static readonly MethodInfo CardPlayTargetGetter =
        AccessTools.PropertyGetter(typeof(CardPlay), nameof(CardPlay.Target));

    internal bool TryMatchPowerApplication(
        int index,
        MethodInfo method,
        [NotNullWhen(true)] out PowerApplicationRecipe? recipe)
    {
        recipe = null;
        if (!TryGetPowerApplication(method, out var powerType, out var multipleTargets))
        {
            return false;
        }

        var code = Body.Instructions;
        var cursor = index - 1;
        // The supported argument tail is: choiceContext; target(s); amount; this.Owner.Creature; this; false.
        // Walk backwards through each expression so the receiver and input loads are checked along with their getters.
        if (cursor < 0 || !HarmonyIl.LoadsInt32(code[cursor], 0))
        {
            return false;
        }

        cursor--;
        if (!TryReadReceiver(ref cursor) ||
            !TryReadOwnerCreature(ref cursor) ||
            !TryReadPowerAmount(ref cursor, out var amount, out var captureIndex) ||
            !TryReadTarget(ref cursor, multipleTargets, out var target, out var nullableGetter) ||
            !TryReadParameter(ref cursor, 1) ||
            !HasSupportedArgumentFlow(code, cursor + 1, index, nullableGetter) ||
            !DiscardsCommandResult(index))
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
            var code = Body.Instructions;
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

            return TryReadCall(code, ref cursor, CardCombatStateGetter) && TryReadReceiver(ref cursor);
        }

        if (TryReadCall(Body.Instructions, ref cursor, CardPlayTargetGetter))
        {
            target = PowerTarget.Selected;
            return TryReadParameter(ref cursor, 2);
        }

        target = PowerTarget.Owner;
        return TryReadOwnerCreature(ref cursor);
    }
}
