using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Damage;

using Registry = MethodMirrorRegistry<AbstractModel, AfterDamageReceivedMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.AfterDamageReceived and its late phase.
internal static class AfterDamageReceivedMirrors
{
    private static readonly MirrorMethodSpec AfterDamageReceived = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterDamageReceived),
        [
            typeof(PlayerChoiceContext),
            typeof(Creature),
            typeof(DamageResult),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel)
        ]);

    private static readonly MirrorMethodSpec AfterDamageReceivedLate = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterDamageReceivedLate),
        [
            typeof(PlayerChoiceContext),
            typeof(Creature),
            typeof(DamageResult),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel)
        ]);

    private static readonly Registry Registry = CreateRegistry();
    private static readonly Registry LateRegistry = new(AfterDamageReceivedLate);

    public static void Invoke(AbstractModel listener, AfterDamageReceivedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    public static void InvokeLate(AbstractModel listener, AfterDamageReceivedMirrorContext context)
    {
        LateRegistry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterDamageReceived);

        // Sleep transitions are incomplete. AsleepPower and SlumberPower can change the next move
        // on HP loss, and waking from AsleepPower also removes Plating. End-turn previews retain
        // the existing intent and powers. EmotionChip and LavaLamp affect later turns or rewards.
        registry.RegisterIgnored<AsleepPower>();
        registry.Register<BeatingRemnant>(HandleBeatingRemnant);
        registry.Register<CentennialPuzzle>(HandleCentennialPuzzle);
        registry.Register<CurlUpPower>(HandleCurlUpPower);
        registry.Register<DemonTongue>(HandleDemonTongue);
        registry.RegisterIgnored<EmotionChip>();
        registry.Register<FlameBarrierPower>(HandleFlameBarrierPower);
        registry.Register<FlutterPower>(HandleFlutterPower);
        registry.Register<HardenedShellPower>(HandleHardenedShellPower);
        registry.Register<ImpaledPower>(ImpaledPowerMirrors.AfterDamageReceived);
        registry.RegisterIgnored<LagavulinMatriarch>();
        registry.RegisterIgnored<LavaLamp>();
        registry.Register<InfernoPower>(HandleInfernoPower);
        registry.Register<PersonalHivePower>(HandlePersonalHivePower);
        registry.Register<PlowPower>(HandlePlowPower);
        registry.Register<ReflectPower>(HandleReflectPower);
        registry.Register<RupturePower>(HandleRupturePower);
        registry.Register<SelfFormingClay>(HandleSelfFormingClay);
        registry.Register<ShriekPower>(HandleShriekPower);
        registry.Register<SlipperyPower>(HandleSlipperyPower);
        registry.RegisterIgnored<SlumberPower>();
        registry.Register<TheGambitPower>(HandleTheGambitPower);

        return registry;
    }

    private static void HandleBeatingRemnant(BeatingRemnant relic, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == relic.Owner.Creature)
        {
            var state = context.StateStore.Get(relic, () => new BeatingRemnantPredictionState(relic));
            state.DamageReceivedThisTurn += context.Result.UnblockedDamage;
        }
    }

    private static void HandleCentennialPuzzle(CentennialPuzzle relic, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target != relic.Owner.Creature || context.Result.UnblockedDamage <= 0)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new CentennialPuzzlePredictionState(relic));
        if (!state.UsedThisCombat)
        {
            state.UsedThisCombat = true;
            context.Simulator.Draw(relic.Owner, relic.DynamicVars.Cards.BaseValue);
        }
    }

    private static void HandleCurlUpPower(CurlUpPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target != power.Owner || !context.Props.IsPoweredAttack() || context.Source is null)
        {
            return;
        }

        var state = context.StateStore.Get<CurlUpPredictionState>(power);
        if (state.PlayedCard is null)
        {
            state.PlayedCard = context.Source.Original;
        }
    }

    private static void HandleDemonTongue(DemonTongue relic, AfterDamageReceivedMirrorContext context)
    {
        if (context.State.CurrentSide == relic.Owner.Creature.Side &&
            context.Target == relic.Owner.Creature &&
            context.Result.UnblockedDamage > 0)
        {
            var state = context.StateStore.Get(relic, () => new DemonTonguePredictionState(relic));
            if (!state.TriggeredThisTurn)
            {
                state.TriggeredThisTurn = true;
                context.Simulator.Heal(relic.Owner.Creature, context.Result.UnblockedDamage);
            }
        }
    }

    private static void HandleFlameBarrierPower(FlameBarrierPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && context.Dealer is not null && context.Props.IsPoweredAttack())
        {
            context.Simulator.Damage(
                context.Dealer,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleFlutterPower(FlutterPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && context.Result.UnblockedDamage != 0 && context.Props.IsPoweredAttack())
        {
            context.Simulator.DecrementPower(power);

            if (context.State.GetPowerAmount(power) <= 0)
            {
                context.Simulator.Stun(power.Owner);
            }
        }
    }

    private static void HandleHardenedShellPower(HardenedShellPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && !context.Result.WasFullyBlocked)
        {
            var state = context.StateStore.Get(power, () => new HardenedShellPredictionState(power));
            state.DamageReceivedThisTurn += context.Result.UnblockedDamage;

            if (state.DamageReceivedThisTurn >= context.State.GetPowerAmount(power))
            {
                context.State.GetCreature(power.Owner).HpDisplay = HpDisplay.InfiniteWithNumbers;
            }
        }
    }

    private static void HandleInfernoPower(InfernoPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner &&
            context.Result.UnblockedDamage > 0 &&
            context.State.CurrentSide == power.Owner.Side)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandlePersonalHivePower(PersonalHivePower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && context.Dealer is not null && context.Props.IsPoweredAttack())
        {
            var dealer = context.Dealer;
            if (dealer.Monster is Osty)
            {
                dealer = dealer.PetOwner?.Creature;
            }

            if (dealer?.Player is { } player)
            {
                context.Simulator.CreateAndAddGeneratedCardsToCombat<Dazed>(
                    player,
                    PileType.Draw,
                    context.State.GetPowerAmount(power),
                    creator: null,
                    CardPilePosition.Random);
            }
        }
    }

    private static void HandlePlowPower(PlowPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target != power.Owner || context.Result.UnblockedDamage <= 0 ||
            context.State.GetCreature(power.Owner).CurrentHp > context.State.GetPowerAmount(power))
        {
            return;
        }

        var temporaryPowers = context.State.GetPowerInstances<TemporaryStrengthPower>(power.Owner).ToArray();
        foreach (var temporaryStrength in temporaryPowers)
        {
            context.Simulator.RemovePower(temporaryStrength);
        }

        context.Simulator.RemovePower<StrengthPower>(power.Owner);
        context.Simulator.Stun(power.Owner);
        context.Simulator.RemovePower(power);
    }

    private static void HandleReflectPower(ReflectPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner &&
            context.Result.BlockedDamage > 0 &&
            context.Props.IsPoweredAttack() &&
            context.Dealer is not null)
        {
            context.Simulator.Damage(context.Dealer, context.Result.BlockedDamage, ValueProp.Unpowered, power.Owner);
        }
    }

    private static void HandleRupturePower(RupturePower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner &&
            context.Result.UnblockedDamage > 0 &&
            context.State.CurrentSide == power.Owner.Side)
        {
            var amount = context.State.GetPowerAmount(power);
            var amounts = context.StateStore.Get<RupturePredictionState>(power).Amounts;
            if (context.Source is { } card && amounts.TryGetValue(card.Original, out var pending))
            {
                amounts[card.Original] = pending + amount;
            }
            else
            {
                context.Simulator.ApplyPower<StrengthPower>(power.Owner, amount, power.Owner, null);
            }
        }
    }

    private static void HandleSelfFormingClay(SelfFormingClay relic, AfterDamageReceivedMirrorContext context)
    {
        if (context.Simulator.IsInProgress && context.Target == relic.Owner.Creature &&
            context.Result.UnblockedDamage > 0)
        {
            context.Simulator.ApplyPower<SelfFormingClayPower>(
                context.Target,
                relic.DynamicVars["BlockNextTurn"].BaseValue,
                relic.Owner.Creature,
                null);
        }
    }

    private static void HandleShriekPower(ShriekPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && context.Result.UnblockedDamage > 0 &&
            context.State.GetCreature(power.Owner).CurrentHp <= context.State.GetPowerAmount(power))
        {
            context.Simulator.Stun(power.Owner);
            context.Simulator.RemovePower(power);
        }
    }

    private static void HandleSlipperyPower(SlipperyPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner && context.Result.UnblockedDamage >= 1)
        {
            context.Simulator.DecrementPower(power);
        }
    }

    private static void HandleTheGambitPower(TheGambitPower power, AfterDamageReceivedMirrorContext context)
    {
        if (context.Target == power.Owner &&
            context.Props.IsPoweredAttack() &&
            context.Result.UnblockedDamage > 0)
        {
            context.Simulator.RemovePower(power);
            context.Simulator.Kill(power.Owner);
        }
    }
}

internal sealed class AfterDamageReceivedMirrorContext : CombatMirrorContext
{
    public required Creature Target { get; init; }

    public required DamageResult Result { get; init; }

    public required ValueProp Props { get; init; }

    public required Creature? Dealer { get; init; }

    public required PredictedCard? Source { get; init; }
}

internal sealed class CentennialPuzzlePredictionState(CentennialPuzzle relic)
{
    public bool UsedThisCombat { get; set; } = relic.UsedThisCombat;
}

internal sealed class DemonTonguePredictionState(DemonTongue relic)
{
    public bool TriggeredThisTurn { get; set; } = relic._triggeredThisTurn;
}

internal sealed class BeatingRemnantPredictionState(BeatingRemnant relic)
{
    public decimal DamageReceivedThisTurn { get; set; } = relic._damageReceivedThisTurn;
}

internal sealed class HardenedShellPredictionState(HardenedShellPower power)
{
    public decimal DamageReceivedThisTurn { get; set; } =
        power.GetInternalData<HardenedShellPower.Data>().damageReceivedThisTurn;
}
