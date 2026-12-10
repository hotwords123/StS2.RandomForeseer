using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Localization.DynamicVars;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo SummonGetter =
        AccessTools.PropertyGetter(typeof(DynamicVarSet), nameof(DynamicVarSet.Summon));

    private bool MatchesOwnerSummon(int index)
    {
        var code = Body.Instructions;
        var cursor = index - 1;
        // Read the source, amount, owner and choice context in reverse stack order.
        return TryReadReceiver(ref cursor) &&
            TryReadDynamicVarGetter(code, ref cursor, typeof(decimal), out var getter) && getter == SummonGetter &&
            TryReadDynamicVars(ref cursor) &&
            TryReadOwnerPlayer(ref cursor) &&
            TryReadParameter(ref cursor, 1) &&
            IsStraightLine(code, cursor + 1, index) &&
            DiscardsCommandResult(index);
    }
}
