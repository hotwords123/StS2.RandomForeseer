using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Mirrors.Hooks.Death;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

internal static class PossessPowerMirrors
{
    public static void AfterPowerAmountChanged(PossessSpeedPower power, PowerAmountChangedMirrorContext context) =>
        Record<DexterityPower>(power, power.StolenDexterity, context);

    public static void AfterPowerAmountChanged(PossessStrengthPower power, PowerAmountChangedMirrorContext context) =>
        Record<StrengthPower>(power, power.StolenStrength, context);

    public static void AfterDeath(PossessSpeedPower power, AfterDeathMirrorContext context) =>
        Restore<DexterityPower>(power, power.StolenDexterity, context);

    public static void AfterDeath(PossessStrengthPower power, AfterDeathMirrorContext context) =>
        Restore<StrengthPower>(power, power.StolenStrength, context);

    private static void Record<TStat>(
        PowerModel power,
        Dictionary<Creature, decimal> original,
        PowerAmountChangedMirrorContext context)
        where TStat : PowerModel
    {
        if (context.Applier != power.Owner || !context.Target.IsPlayer ||
            context.Power is not TStat || context.Amount >= 0m)
        {
            return;
        }

        var stolen = GetStolenAmounts(power, original, context);
        stolen[context.Target] = stolen.GetValueOrDefault(context.Target) + context.Amount;
    }

    private static void Restore<TStat>(
        PowerModel power,
        Dictionary<Creature, decimal> original,
        AfterDeathMirrorContext context)
        where TStat : PowerModel
    {
        if (context.WasRemovalPrevented || context.Creature != power.Owner)
        {
            return;
        }

        foreach (var (target, amount) in GetStolenAmounts(power, original, context))
        {
            context.Simulator.ApplyPower<TStat>(target, -amount, null, null);
        }
    }

    private static Dictionary<Creature, decimal> GetStolenAmounts(
        PowerModel power,
        Dictionary<Creature, decimal> original,
        CombatMirrorContext context) =>
        context.StateStore.Get(power, () => new State(original)).StolenAmounts;

    private sealed class State(Dictionary<Creature, decimal> stolenAmounts)
    {
        public Dictionary<Creature, decimal> StolenAmounts { get; } = new(stolenAmounts);
    }
}
