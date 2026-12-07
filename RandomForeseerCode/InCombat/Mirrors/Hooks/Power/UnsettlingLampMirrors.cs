using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

internal static class UnsettlingLampMirrors
{
    public static void BeforePowerAmountChanged(UnsettlingLamp relic, PowerAmountChangedMirrorContext context)
    {
        var state = GetState(relic, context.StateStore);
        var owner = relic.Owner.Creature;
        if (state.TriggeringCard != null || state.IsFinishedTriggering || context.CardSource is not { } card ||
            context.Applier != owner || context.Target.Side == owner.Side || !context.Power.IsVisible ||
            context.Power.GetTypeForAmount(context.Amount) != PowerType.Debuff ||
            context.State.GetPower<ArtifactPower>(context.Target) != null)
        {
            return;
        }

        state.TriggeringCard = card.Original;
        state.DoubledUnderlyingPowerType = (context.Power as ITemporaryPower)?.InternallyAppliedPower.GetType();
    }

    public static decimal ModifyPowerAmountGivenMultiplicative(
        UnsettlingLamp relic,
        ModifyPowerAmountMirrorContext context)
    {
        var state = GetState(relic, context.StateStore);
        return state.TriggeringCard != null && context.CardSource?.Original == state.TriggeringCard &&
               !state.IsFinishedTriggering && context.Power.GetType() != state.DoubledUnderlyingPowerType &&
               context.Power.GetTypeForAmount(context.Amount) == PowerType.Debuff
            ? 2m
            : 1m;
    }

    public static void AfterCardPlayed(UnsettlingLamp relic, AfterCardPlayedMirrorContext context)
    {
        var state = GetState(relic, context.StateStore);
        if (context.Card.Original == state.TriggeringCard)
        {
            state.IsFinishedTriggering = true;
        }
    }

    private static State GetState(UnsettlingLamp relic, PredictionStateStore store)
    {
        return store.Get(relic, () => new State(relic));
    }

    private sealed class State(UnsettlingLamp relic)
    {
        public CardModel? TriggeringCard { get; set; }
        public Type? DoubledUnderlyingPowerType { get; set; }
        public bool IsFinishedTriggering { get; set; } = relic._isFinishedTriggering || relic._triggeringCard != null;
    }
}
