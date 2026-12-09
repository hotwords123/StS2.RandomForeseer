using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Potion;

internal static class BeltBuckleMirrors
{
    public static void AfterPotionUsed(BeltBuckle relic, AfterPotionUsedMirrorContext context)
    {
        var applied = GetState(relic, context);
        if (!applied.Value && context.Simulator.IsInProgress && !context.State.GetPotions(relic.Owner).Any())
        {
            applied.Value = true;
            context.Simulator.ApplyPower<DexterityPower>(
                relic.Owner.Creature, relic.DynamicVars.Dexterity.BaseValue, applier: null, cardSource: null);
        }
    }

    public static void AfterPotionProcured(BeltBuckle relic, AfterPotionProcuredMirrorContext context)
    {
        var applied = GetState(relic, context);
        if (applied.Value && context.Simulator.IsInProgress && context.State.GetPotions(relic.Owner).Any())
        {
            applied.Value = false;
            context.Simulator.ApplyPower<DexterityPower>(
                relic.Owner.Creature, -relic.DynamicVars.Dexterity.BaseValue, applier: null, cardSource: null);
        }
    }

    private static FlagPredictionState GetState(BeltBuckle relic, CombatMirrorContext context) =>
        context.StateStore.Get(relic, () => new FlagPredictionState(relic._dexterityApplied));
}
