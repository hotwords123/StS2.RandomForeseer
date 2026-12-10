using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo HpLossGetter =
        AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.HpLoss));

    private bool MatchesOwnerHpLoss(int index, MethodInfo method)
    {
        var parameters = method.GetParameters();
        if (parameters.Length != 6 || parameters[2].ParameterType != typeof(decimal))
        {
            return false;
        }

        var code = Body.Instructions;
        var cursor = index - 1;
        // Read cardPlay, this, the HP-loss flags, HpLoss.BaseValue, Owner.Creature and choiceContext backwards.
        if (!TryReadParameter(ref cursor, 2) || !TryReadReceiver(ref cursor) ||
            cursor < 0 || !HarmonyIl.LoadsInt32(code[cursor], (int)DamageProps.cardHpLoss))
        {
            return false;
        }

        cursor--;
        return TryReadDynamicVarGetter(code, ref cursor, typeof(decimal), out var getter) && getter == HpLossGetter &&
            TryReadDynamicVars(ref cursor) &&
            TryReadOwnerCreature(ref cursor) &&
            TryReadParameter(ref cursor, 1) &&
            IsStraightLine(code, cursor + 1, index) &&
            DiscardsCommandResult(index);
    }
}
