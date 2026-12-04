using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

internal static class TemporaryPowerMirrors
{
    public static void BeforeApplied(PowerModel power, PowerAppliedMirrorContext context)
    {
        ApplyUnderlyingPower(
            power, context.Simulator, context.Target, context.Amount, context.Applier, context.CardSource);
    }

    public static void AfterPowerAmountChanged(PowerModel power, PowerAmountChangedMirrorContext context)
    {
        // The initial full amount is already accounted for by BeforeApplied.
        if (context.Power == power && context.Amount != context.State.GetPowerAmount(power))
        {
            ApplyUnderlyingPower(
                power, context.Simulator, power.Owner, context.Amount, context.Applier, context.CardSource);
        }
    }

    public static void AfterSideTurnEnd(PowerModel power, SideTurnEndMirrorContext context)
    {
        var owner = power.Owner;
        if (!context.Participants.Contains(owner))
        {
            return;
        }

        context.Simulator.RemovePower(power);
        ApplyUnderlyingPower(power, context.Simulator, owner, -context.State.GetPowerAmount(power), owner, null);
    }

    public static void AfterSideTurnEndThorns(TemporaryThornsPower power, SideTurnEndMirrorContext context)
    {
        var owner = power.Owner;
        if (owner.Side == context.Side)
        {
            return;
        }

        context.Simulator.RemovePower(power);
        if (context.State.GetPower<ThornsPower>(owner) is { } thorns)
        {
            context.Simulator.ModifyPowerAmount(thorns, -context.State.GetPowerAmount(power), owner, null);
        }
    }

    private static void ApplyUnderlyingPower(
        PowerModel power,
        CombatPredictionSimulator simulator,
        Creature target,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource)
    {
        switch (power)
        {
            case TemporaryStrengthPower strength:
                simulator.ApplyPower<StrengthPower>(target, strength.Sign * amount, applier, cardSource);
                break;

            case TemporaryDexterityPower dexterity:
                simulator.ApplyPower<DexterityPower>(target, dexterity.Sign * amount, applier, cardSource);
                break;

            case TemporaryFocusPower focus:
                simulator.ApplyPower<FocusPower>(target, focus.Sign * amount, applier, cardSource);
                break;

            case TemporaryThornsPower:
                simulator.ApplyPower<ThornsPower>(target, amount, applier, cardSource);
                break;
        }
    }
}
