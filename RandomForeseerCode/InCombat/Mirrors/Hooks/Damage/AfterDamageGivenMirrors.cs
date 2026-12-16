using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Achievements;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Damage;

using Registry = MethodMirrorRegistry<AbstractModel, AfterDamageGivenMirrorContext>;

internal static class AfterDamageGivenMirrors
{
    private static readonly MirrorMethodSpec AfterDamageGiven = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterDamageGiven),
        [
            typeof(PlayerChoiceContext),
            typeof(Creature),
            typeof(DamageResult),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel)
        ]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterDamageGivenMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterDamageGiven);

        registry.RegisterIgnored<SkillIronclad2Achievement>();
        registry.Register<ConcoctPower>(HandleConcoctPower);
        registry.Register<EnvenomPower>(HandleEnvenomPower);
        registry.Register<ImbalancedPower>(HandleImbalancedPower);
        registry.Register<MightyWings>(HandleMightyWings);
        registry.Register<MonarchsGazePower>(HandleMonarchsGazePower);
        registry.Register<PaperCutsPower>(HandlePaperCutsPower);
        registry.Register<ReaperFormPower>(HandleReaperFormPower);
        registry.Register<SicEmPower>(HandleSicEmPower);
        registry.Register<UnderworldPower>(HandleUnderworldPower);

        return registry;
    }

    private static void HandleConcoctPower(ConcoctPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer == power.Owner &&
            context.Props.IsPoweredAttack() &&
            context.Result.UnblockedDamage > 0)
        {
            context.Simulator.ApplyPower<PoisonPower>(
                context.Target,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleEnvenomPower(EnvenomPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer == power.Owner &&
            context.Props.IsPoweredAttack() &&
            context.Result.UnblockedDamage > 0)
        {
            context.Simulator.ApplyPower<PoisonPower>(
                context.Target,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleImbalancedPower(ImbalancedPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer == power.Owner && context.Result.WasFullyBlocked)
        {
            // BowlbugRock normally sets IsOffBalance and stuns itself after Headbutt.
            // The intent simulation skips the move body, so record the next-move stun here.
            context.Simulator.Stun(power.Owner);
        }
    }

    private static void HandleMightyWings(MightyWings relic, AfterDamageGivenMirrorContext context)
    {
        if (context.Props.IsPoweredAttack() && context.Dealer != null &&
            (context.Dealer == relic.Owner.Creature || context.Dealer == relic.Owner.Osty) &&
            context.Result.TotalDamage >= relic.DynamicVars["DamageThreshold"].BaseValue)
        {
            context.Simulator.ApplyPower<StrengthPower>(
                relic.Owner.Creature,
                relic.DynamicVars.Strength.BaseValue,
                null,
                null);
        }
    }

    private static void HandleMonarchsGazePower(MonarchsGazePower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer == power.Owner && context.Props.IsPoweredAttack())
        {
            context.Simulator.ApplyPower<MonarchsGazeStrengthDownPower>(
                context.Target,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandlePaperCutsPower(PaperCutsPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer == power.Owner && context.Target.IsPlayer &&
            context.Props.IsPoweredAttack() && context.Result.UnblockedDamage > 0)
        {
            context.Simulator.LoseMaxHp(context.Target, context.State.GetPowerAmount(power), cardSource: null);
        }
    }

    private static void HandleReaperFormPower(ReaperFormPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer != null &&
            (context.Dealer == power.Owner || context.Dealer.PetOwner?.Creature == power.Owner) &&
            context.Props.IsPoweredAttack() &&
            context.Result.TotalDamage > 0)
        {
            context.Simulator.ApplyPower<DoomPower>(
                context.Target,
                context.Result.TotalDamage * context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleSicEmPower(SicEmPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer is { Monster: Osty, PetOwner: { } summoner } &&
            summoner.Creature == power.Applier &&
            context.Target == power.Owner)
        {
            context.Simulator.SummonOsty(summoner, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleUnderworldPower(UnderworldPower power, AfterDamageGivenMirrorContext context)
    {
        if (context.Dealer != null &&
            context.Dealer.Side == power.Owner.Side &&
            context.Dealer != power.Owner &&
            context.Dealer.PetOwner != power.Owner.Player &&
            context.Props.IsPoweredAttack() &&
            context.Result.TotalDamage > 0)
        {
            context.Simulator.ApplyPower<DoomPower>(
                context.Target,
                context.Result.TotalDamage * context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }
}

internal sealed class AfterDamageGivenMirrorContext : CombatMirrorContext
{
    public required Creature Target { get; init; }

    public required DamageResult Result { get; init; }

    public required ValueProp Props { get; init; }

    public required Creature? Dealer { get; init; }

    public required PredictedCard? Source { get; init; }
}
