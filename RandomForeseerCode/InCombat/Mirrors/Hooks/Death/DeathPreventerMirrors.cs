using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Death;

internal static class FairyInABottleMirrors
{
    public static bool ShouldDie(FairyInABottle potion, ShouldDieMirrorContext context)
    {
        return context.Creature != potion.Owner.Creature;
    }

    public static void AfterPreventingDeath(
        FairyInABottle potion,
        AfterPreventingDeathMirrorContext context)
    {
        context.Simulator.OnUseWrapper(potion, context.Creature, out _);
    }
}

internal static class LizardTailMirrors
{
    public static bool ShouldDieLate(LizardTail relic, ShouldDieMirrorContext context)
    {
        if (context.Creature == relic.Owner.Creature)
        {
            return GetState(relic, context).WasUsed;
        }

        return true;
    }

    public static void AfterPreventingDeath(LizardTail relic, AfterPreventingDeathMirrorContext context)
    {
        GetState(relic, context).WasUsed = true;

        var maxHp = context.State.GetCreature(context.Creature).MaxHp;
        var amount = Math.Max(1m, maxHp * (relic.DynamicVars.Heal.BaseValue / 100m));
        context.Simulator.Heal(context.Creature, amount);
    }

    private static State GetState(LizardTail relic, CombatMirrorContext context)
    {
        return context.StateStore.Get(relic, () => new State(relic));
    }

    private sealed class State(LizardTail relic)
    {
        public bool WasUsed { get; set; } = relic.WasUsed;
    }
}
