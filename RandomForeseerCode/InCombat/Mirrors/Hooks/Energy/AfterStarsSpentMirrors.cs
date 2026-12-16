using Godot;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Energy;

using Registry = MethodMirrorRegistry<AbstractModel, AfterStarsSpentMirrorContext>;

/// <summary>Mirrors <see cref="AbstractModel.AfterStarsSpent"/>.</summary>
internal static class AfterStarsSpentMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterStarsSpentMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterStarsSpent),
            [typeof(int), typeof(Player)]));
        registry.Register<ChildOfTheStarsPower>(HandleChildOfTheStarsPower);
        registry.Register<GalacticDust>(HandleGalacticDust);
        registry.Register<MiniRegent>(HandleMiniRegent);
        return registry;
    }

    private static void HandleChildOfTheStarsPower(ChildOfTheStarsPower power, AfterStarsSpentMirrorContext context)
    {
        if (context.Amount > 0 && context.Spender == power.Owner.Player)
        {
            var block = context.State.GetPowerAmount(power) * context.Amount;
            context.Simulator.GainBlock(power.Owner, block, ValueProp.Unpowered);
        }
    }

    private static void HandleGalacticDust(GalacticDust relic, AfterStarsSpentMirrorContext context)
    {
        if (context.Spender != relic.Owner)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new CounterPredictionState(relic.StarsSpent));
        state.Value += context.Amount;
        var threshold = relic.DynamicVars.Stars.IntValue;
        if (state.Value >= threshold)
        {
            var triggers = Mathf.FloorToInt((float)state.Value / threshold);
            context.Simulator.GainBlock(
                relic.Owner.Creature,
                triggers * relic.DynamicVars.Block.IntValue,
                ValueProp.Unpowered);
            state.Value %= threshold;
        }
    }

    private static void HandleMiniRegent(MiniRegent relic, AfterStarsSpentMirrorContext context)
    {
        if (context.Spender != relic.Owner)
        {
            return;
        }

        var used = context.StateStore.Get(relic, () => new FlagPredictionState(relic._usedThisTurn));
        if (used.Value)
        {
            return;
        }

        used.Value = true;
        var owner = relic.Owner.Creature;
        context.Simulator.ApplyPower<StrengthPower>(
            owner,
            relic.DynamicVars.Strength.BaseValue,
            owner,
            cardSource: null);
    }
}

internal sealed class AfterStarsSpentMirrorContext : CombatMirrorContext
{
    public required Player Spender { get; init; }

    public required int Amount { get; init; }
}
