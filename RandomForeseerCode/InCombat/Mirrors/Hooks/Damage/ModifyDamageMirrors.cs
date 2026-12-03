using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Attack;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Damage;

using Registry = MethodMirrorRegistry<AbstractModel, ModifyDamageMirrorContext, decimal>;

// Mirrors the additive and multiplicative listener passes inside Hook.ModifyDamage.
internal static class ModifyDamageMirrors
{
    private static readonly MirrorMethodSpec ModifyDamageAdditive = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ModifyDamageAdditive),
        [
            typeof(Creature),
            typeof(decimal),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel),
            typeof(CardPlay)
        ]);

    private static readonly MirrorMethodSpec ModifyDamageMultiplicative = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ModifyDamageMultiplicative),
        [
            typeof(Creature),
            typeof(decimal),
            typeof(ValueProp),
            typeof(Creature),
            typeof(CardModel),
            typeof(CardPlay)
        ]);

    private static readonly Registry AdditiveRegistry = CreateAdditiveRegistry();
    private static readonly Registry MultiplicativeRegistry = CreateMultiplicativeRegistry();

    public static decimal InvokeAdditive(AbstractModel listener, ModifyDamageMirrorContext context)
    {
        return AdditiveRegistry.TryInvokeRegistered(listener, context, out var result)
            ? result.Value
            : InvokeOriginalAdditive(listener, context);
    }

    public static decimal InvokeMultiplicative(AbstractModel listener, ModifyDamageMirrorContext context)
    {
        return MultiplicativeRegistry.TryInvokeRegistered(listener, context, out var result)
            ? result.Value
            : InvokeOriginalMultiplicative(listener, context);
    }

    private static decimal InvokeOriginalAdditive(AbstractModel listener, ModifyDamageMirrorContext context)
    {
        return listener.ModifyDamageAdditive(
            context.Target,
            context.Amount,
            context.Props,
            context.Dealer,
            context.CardSource?.Preview,
            context.CardPlay);
    }

    private static decimal InvokeOriginalMultiplicative(AbstractModel listener, ModifyDamageMirrorContext context)
    {
        return listener.ModifyDamageMultiplicative(
            context.Target,
            context.Amount,
            context.Props,
            context.Dealer,
            context.CardSource?.Preview,
            context.CardPlay);
    }

    private static Registry CreateAdditiveRegistry()
    {
        var registry = new Registry(ModifyDamageAdditive);

        registry.Register<AccuracyPower>(HandleAccuracyPower);
        registry.Register<CalcifyPower>(HandleCalcifyPower);
        registry.Register<LeadershipPower>(HandleLeadershipPower);
        registry.Register<OneForAllPower>(HandleOneForAllPower);
        registry.Register<PhantomBladesPower>(HandlePhantomBladesPower);
        registry.Register<StrengthPower>(HandleStrengthPower);
        registry.Register<TaintedPower>(HandleTaintedPower);
        registry.Register<VigorPower>(VigorPowerMirrors.ModifyDamageAdditive);

        return registry;
    }

    private static Registry CreateMultiplicativeRegistry()
    {
        var registry = new Registry(ModifyDamageMultiplicative);

        registry.Register<ColossusPower>(HandleColossusPower);
        registry.Register<DislikeYouPower>(HandleDislikeYouPower);
        registry.Register<FlankingPower>(HandleFlankingPower);
        registry.Register<GigantificationPower>(GigantificationPowerMirrors.ModifyDamageMultiplicative);
        registry.Register<HangPower>(HandleHangPower);
        registry.Register<HoningPower>(HandleHoningPower);
        registry.Register<InterceptPower>(HandleInterceptPower);
        registry.Register<KnockdownPower>(HandleKnockdownPower);
        registry.Register<LethalityPower>(HandleLethalityPower);
        registry.Register<SerratedArrowsPower>(HandleSerratedArrowsPower);
        registry.Register<SlowPower>(HandleSlowPower);
        registry.Register<SurroundedPower>(HandleSurroundedPower);
        registry.Register<TrackingPower>(HandleTrackingPower);
        registry.Register<VulnerablePower>(HandleVulnerablePower);
        registry.Register<WahHammer>(HandleWahHammer);
        registry.Register<WeakPower>(HandleWeakPower);

        registry.Register<PenNib>(HandlePenNib);
        registry.Register<UndyingSigil>(HandleUndyingSigil);

        return registry;
    }

    private static decimal HandleWahHammer(WahHammer card, ModifyDamageMirrorContext context)
    {
        return context.CardSource?.References(card) == true && context.Target is { } target &&
               context.State.HasPower<ImpaledPower>(target)
            ? 2m
            : 1m;
    }

    private static decimal HandleAccuracyPower(AccuracyPower power, ModifyDamageMirrorContext context)
    {
        return context.Dealer == power.Owner && context.Props.IsPoweredAttack() &&
               context.CardSource?.Preview.Tags.Contains(CardTag.Shiv) == true
            ? context.State.GetPowerAmount(power)
            : 0;
    }

    private static decimal HandleCalcifyPower(CalcifyPower power, ModifyDamageMirrorContext context)
    {
        return context.Dealer is { Monster: Osty } dealer && dealer.PetOwner?.Creature == power.Owner &&
               context.Props.IsPoweredAttack()
            ? context.State.GetPowerAmount(power)
            : 0;
    }

    private static decimal HandleLeadershipPower(LeadershipPower power, ModifyDamageMirrorContext context)
    {
        return context.Dealer is { } dealer && dealer != power.Owner && dealer.Side == power.Owner.Side &&
               context.Props.IsPoweredAttack()
            ? context.State.GetPowerAmount(power)
            : 0;
    }

    private static decimal HandleOneForAllPower(OneForAllPower power, ModifyDamageMirrorContext context)
    {
        if (!context.Props.IsPoweredAttack() ||
            context.CardSource is not { } card ||
            card.Preview.Owner.Creature != power.Owner ||
            (context.CardPlay?.Card.EnergyCost.CostsX ?? card.Preview.EnergyCost.CostsX))
        {
            return 0;
        }

        var energyCost = context.CardPlay is { } cardPlay
            ? (cardPlay.IsAutoPlay ? cardPlay.Resources.EnergyValue : cardPlay.Resources.EnergySpent)
            : card.GetEnergyCostWithModifiers(context.Simulator);
        return energyCost == 0 ? context.State.GetPowerAmount(power) : 0;
    }

    private static decimal HandlePhantomBladesPower(PhantomBladesPower power, ModifyDamageMirrorContext context)
    {
        if (!context.Props.IsPoweredAttack() ||
            context.CardSource?.Preview.Tags.Contains(CardTag.Shiv) != true ||
            context.Dealer != power.Owner)
        {
            return 0;
        }

        var shivFinished = CombatManager.Instance.History.CardPlaysFinished.Any(entry =>
                entry.HappenedThisTurn(context.CombatState) && entry.CardPlay.Player == power.Owner.Player &&
                entry.CardPlay.Card.Tags.Contains(CardTag.Shiv)) ||
            context.History.OfType<CombatPredictionCardPlayFinishedEntry>().Any(entry =>
                entry.CardPlay.Player == power.Owner.Player && entry.Card.Preview.Tags.Contains(CardTag.Shiv));
        return shivFinished ? 0 : context.State.GetPowerAmount(power);
    }

    private static decimal HandleStrengthPower(StrengthPower power, ModifyDamageMirrorContext context)
    {
        return context.Dealer == power.Owner && context.Props.IsPoweredAttack()
            ? context.State.GetPowerAmount(power)
            : 0;
    }

    private static decimal HandleTaintedPower(TaintedPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.Props.IsPoweredAttack()
            ? context.State.GetPowerAmount(power)
            : 0;
    }

    private static decimal HandleColossusPower(ColossusPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.Props.IsPoweredAttack() &&
               context.Dealer is { } dealer && context.State.HasPower<VulnerablePower>(dealer)
            ? power.DynamicVars["DamageDecrease"].BaseValue
            : 1;
    }

    private static decimal HandleDislikeYouPower(DislikeYouPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.Props.IsPoweredAttack() &&
               context.Props.HasFlag(ValueProp.FromArrow)
            ? 1 + context.State.GetPowerAmount(power) / 100m
            : 1;
    }

    private static decimal HandleFlankingPower(FlankingPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.Props.IsPoweredAttack() && context.Dealer != power.Applier
            ? context.State.GetPowerAmount(power)
            : 1;
    }

    private static decimal HandleHangPower(HangPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.CardSource?.Preview is Hang
            ? context.State.GetPowerAmount(power)
            : 1;
    }

    private static decimal HandleHoningPower(HoningPower power, ModifyDamageMirrorContext context)
    {
        return context.Dealer == power.Owner && context.Props.IsPoweredAttack() &&
               context.Props.HasFlag(ValueProp.FromArrow)
            ? 1 + context.State.GetPowerAmount(power) / 100m
            : 1;
    }

    private static decimal HandleInterceptPower(InterceptPower power, ModifyDamageMirrorContext context)
    {
        if (context.Target != power.Owner || !context.Props.IsPoweredAttack())
        {
            return 1;
        }

        var state = context.StateStore.Get(power, () => new InterceptPredictionState(power));
        return state.CoveredCreatures.Count + 1;
    }

    private static decimal HandleKnockdownPower(KnockdownPower power, ModifyDamageMirrorContext context)
    {
        return context.Target == power.Owner && context.Props.IsPoweredAttack() && context.Dealer != power.Applier
            ? context.State.GetPowerAmount(power)
            : 1;
    }

    private static decimal HandleLethalityPower(LethalityPower power, ModifyDamageMirrorContext context)
    {
        var card = context.CardSource;
        if (!context.Props.IsPoweredAttack() || card is null || card.Preview.Owner.Creature != power.Owner)
        {
            return 1;
        }

        var isInPlay = card.GetPile(context.State)?.Type == PileType.Play;
        if (isInPlay && card.Preview.CurrentPlayIndex > 0)
        {
            return 1;
        }

        var attacksStarted = CombatManager.Instance.History.CardPlaysStarted.Count(entry =>
                entry.HappenedThisTurn(context.CombatState) && entry.CardPlay.Player == power.Owner.Player &&
                entry.CardPlay.Card.Type == CardType.Attack) +
            context.History.OfType<CombatPredictionCardPlayStartedEntry>().Count(entry =>
                entry.CardPlay.Player == power.Owner.Player && entry.Card.Preview.Type == CardType.Attack);
        return attacksStarted > (isInPlay && context.CardPlay is not null ? 1 : 0)
            ? 1
            : 1 + context.State.GetPowerAmount(power) / 100m;
    }

    private static decimal HandleSerratedArrowsPower(SerratedArrowsPower power, ModifyDamageMirrorContext context)
    {
        return context.Props.IsPoweredAttack() && context.Dealer is { } dealer &&
               (dealer == power.Owner || power.Owner.Pets.Contains(dealer)) &&
               context.Target is { } target && context.State.HasPower<ImpaledPower>(target)
            ? 1 + context.State.GetPowerAmount(power) / 100m
            : 1;
    }

    private static decimal HandleSlowPower(SlowPower power, ModifyDamageMirrorContext context)
    {
        if (context.Target != power.Owner || !context.Props.IsPoweredAttack())
        {
            return 1;
        }

        var amount = context.StateStore.Get(power,
            () => new CounterPredictionState(power.DynamicVars["SlowAmount"].IntValue)).Value;
        return 1 + 0.1m * amount;
    }

    private static decimal HandleSurroundedPower(SurroundedPower power, ModifyDamageMirrorContext context)
    {
        if (context.Dealer is null || context.Target != power.Owner)
        {
            return 1;
        }

        var facing = context.StateStore.Get(power, () => new SurroundedPredictionState(power)).Facing;
        return facing switch
        {
            SurroundedPower.Direction.Right
                when context.State.HasPower<BackAttackLeftPower>(context.Dealer) => 1.5m,
            SurroundedPower.Direction.Left
                when context.State.HasPower<BackAttackRightPower>(context.Dealer) => 1.5m,
            _ => 1
        };
    }

    private static decimal HandleTrackingPower(TrackingPower power, ModifyDamageMirrorContext context)
    {
        return context.Props.IsPoweredAttack() && context.CardSource is not null && context.Dealer is { } dealer &&
               (dealer == power.Owner || power.Owner.Pets.Contains(dealer)) &&
               context.Target is { } target && context.State.HasPower<WeakPower>(target)
            ? 1 + context.State.GetPowerAmount(power) / 100m
            : 1;
    }

    private static decimal HandleVulnerablePower(VulnerablePower power, ModifyDamageMirrorContext context)
    {
        var target = power.Owner;
        if (context.Target != target || !context.Props.IsPoweredAttack())
        {
            return 1;
        }

        var multiplier = power.DynamicVars["DamageIncrease"].BaseValue;
        var source = context.CardSource?.Preview;
        if (context.Dealer is { } dealer)
        {
            if (dealer.Player?.GetRelic<PaperPhrog>() is { } phrog)
            {
                multiplier = phrog.ModifyVulnerableMultiplier(target, multiplier, context.Props, dealer, source);
            }

            var cruelty = context.State.GetPower<CrueltyPower>(dealer) ??
                (dealer.PetOwner is { } owner ? context.State.GetPower<CrueltyPower>(owner.Creature) : null);
            if (cruelty is not null && cruelty.Owner != target)
            {
                multiplier += context.State.GetPowerAmount(cruelty) / 100m;
            }
        }

        if (context.State.GetPower<DebilitatePower>(target) is { } debilitate)
        {
            multiplier = debilitate.ModifyVulnerableMultiplier(
                target, multiplier, context.Props, context.Dealer, source);
        }

        return multiplier;
    }

    private static decimal HandleWeakPower(WeakPower power, ModifyDamageMirrorContext context)
    {
        var dealer = power.Owner;
        if (context.Dealer != dealer || !context.Props.IsPoweredAttack())
        {
            return 1;
        }

        var multiplier = power.DynamicVars["DamageDecrease"].BaseValue;
        var source = context.CardSource?.Preview;
        if (context.Target is { } target && target.Player?.GetRelic<PaperKrane>() is { } krane)
        {
            multiplier = krane.ModifyWeakMultiplier(target, multiplier, context.Props, dealer, source);
        }

        if (context.State.GetPower<DebilitatePower>(dealer) is { } debilitate)
        {
            multiplier = debilitate.ModifyWeakMultiplier(dealer, multiplier, context.Props, dealer, source);
        }

        return multiplier;
    }

    private static decimal HandlePenNib(PenNib relic, ModifyDamageMirrorContext context)
    {
        if (!context.Props.IsPoweredAttack() ||
            context.CardSource is null ||
            context.Dealer != relic.Owner.Creature && context.Dealer != relic.Owner.Osty)
        {
            return 1;
        }

        var state = context.StateStore.Get(relic, () => new PenNibPredictionState(relic));
        if (state.AttackToDouble is not null)
        {
            return state.AttackToDouble == context.CardSource.Original ? 2 : 1;
        }

        return context.CardPlay is null &&
            context.CardSource.GetPile(context.State)?.Type is not PileType.Play &&
            state.AttacksPlayed == 9
                ? 2
                : 1;
    }

    private static decimal HandleUndyingSigil(UndyingSigil relic, ModifyDamageMirrorContext context)
    {
        return context.Dealer is { } dealer && context.Target == relic.Owner.Creature &&
               dealer != relic.Owner.Creature && context.Props.IsPoweredAttack() &&
               context.State.GetCreature(dealer).CurrentHp <= context.State.GetPowerAmount<DoomPower>(dealer)
            ? relic.DynamicVars["DamageDecrease"].BaseValue
            : 1;
    }
}

internal sealed class ModifyDamageMirrorContext : CombatMirrorContext
{
    public required Creature? Target { get; init; }

    public required Creature? Dealer { get; init; }

    public required decimal Amount { get; set; }

    public required ValueProp Props { get; init; }

    public required PredictedCard? CardSource { get; init; }

    public required CardPlay? CardPlay { get; init; }
}
