using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards;

/// <summary>Mirrors the multipliers registered by <see cref="CalculatedVar.WithMultiplier"/>.</summary>
internal static class CalculatedVarMirrors
{
    private delegate decimal MultiplierCalculator(CalculatedVarMirrorContext context);

    // Register only formulas used in combat resolution. FiendFire, KnifeTrap and Normality
    // use their calculated variables only for display.
    private static readonly Dictionary<(Type CardType, string Name), MultiplierCalculator> Multipliers = new()
    {
        { (typeof(Anguish), CalculatedDamageVar.defaultName), HandleAnguish },
        { (typeof(AshenStrike), CalculatedDamageVar.defaultName), HandleAshenStrike },
        { (typeof(Barrage), Barrage._calculatedHitsKey), HandleBarrage },
        { (typeof(BeatIntoShape), BeatIntoShape._calculatedForgeKey), HandleBeatIntoShape },
        { (typeof(BodySlam), CalculatedDamageVar.defaultName), OwnerBlock },
        { (typeof(Bully), CalculatedDamageVar.defaultName), HandleBully },
        { (typeof(CompileDriver), CompileDriver._calculatedCardsKey), OrbTypeCount },
        { (typeof(CrescentSpear), CalculatedDamageVar.defaultName), HandleCrescentSpear },
        { (typeof(DeathMarch), CalculatedDamageVar.defaultName), HandleDeathMarch },
        { (typeof(DemonicShield), CalculatedBlockVar.defaultName), OwnerBlock },
        { (typeof(Finisher), Finisher._calculatedHitsKey), HandleFinisher },
        { (typeof(Flechettes), Flechettes._calculatedHitsKey), HandleFlechettes },
        { (typeof(GangUp), CalculatedDamageVar.defaultName), HandleGangUp },
        { (typeof(GoldAxe), CalculatedDamageVar.defaultName), HandleGoldAxe },
        { (typeof(HarmonicShield), HarmonicShield._calculatedBlockGainsKey), MelodyCount },
        { (typeof(HelixDrill), HelixDrill._calculatedHitsKey), HandleHelixDrill },
        { (typeof(LunarBlast), LunarBlast._calculatedHitsKey), HandleLunarBlast },
        { (typeof(MelodicShot), MelodicShot._calculatedHitsKey), MelodyCount },
        { (typeof(Mimic), CalculatedBlockVar.defaultName), HandleMimic },
        { (typeof(MindBlast), CalculatedDamageVar.defaultName), HandleMindBlast },
        { (typeof(Mirage), CalculatedBlockVar.defaultName), HandleMirage },
        { (typeof(Murder), CalculatedDamageVar.defaultName), HandleMurder },
        { (typeof(MyShinies), MyShinies._calculatedHitsKey), HandleMyShinies },
        { (typeof(NoEscape), NoEscape._calculatedDoomKey), HandleNoEscape },
        { (typeof(PerfectedStrike), CalculatedDamageVar.defaultName), HandlePerfectedStrike },
        { (typeof(PreciseCut), CalculatedDamageVar.defaultName), HandlePreciseCut },
        { (typeof(Protector), CalculatedDamageVar.defaultName), OstyMaxHp },
        { (typeof(PullFromBelow), PullFromBelow._calculatedHitsKey), HandlePullFromBelow },
        { (typeof(Radiate), Radiate._calculatedHitsKey), HandleRadiate },
        { (typeof(Rattle), Rattle._calculatedHitsKey), HandleRattle },
        { (typeof(Rend), CalculatedDamageVar.defaultName), HandleRend },
        { (typeof(RhythmStrike), RhythmStrike._calculatedHitsKey), MelodyCount },
        { (typeof(Sacrifice), CalculatedBlockVar.defaultName), HandleSacrifice },
        { (typeof(SoulStorm), CalculatedDamageVar.defaultName), HandleSoulStorm },
        { (typeof(SovereignBlade), CalculatedBlockVar.defaultName), HandleSovereignBlade },
        { (typeof(Squeeze), CalculatedDamageVar.defaultName), HandleSqueeze },
        { (typeof(Stack), CalculatedBlockVar.defaultName), HandleStack },
        { (typeof(SteadyCadence), SteadyCadence._calculatedCardsKey), MelodyCount },
        { (typeof(Supermassive), CalculatedDamageVar.defaultName), HandleSupermassive },
        { (typeof(Synchronize), Synchronize._calculatedFocusKey), OrbTypeCount },
        { (typeof(TearAsunder), TearAsunder._calculatedHitsKey), HandleTearAsunder },
        { (typeof(TheTower), CalculatedDamageVar.defaultName), HandleTheTower },
        { (typeof(TimesUp), CalculatedDamageVar.defaultName), HandleTimesUp },
        { (typeof(Unleash), CalculatedDamageVar.defaultName), HandleUnleash },
        { (typeof(Voltaic), Voltaic._calculatedChannelsKey), HandleVoltaic },
        { (typeof(WahSymphony), CalculatedDamageVar.defaultName), HandleWahSymphony }
    };

    public static bool TryCalculateMultiplier(
        CombatPredictionSimulator simulator,
        PredictedCard card,
        string name,
        Creature? target,
        out decimal multiplier)
    {
        if (!Multipliers.TryGetValue((card.Preview.GetType(), name), out var calculate))
        {
            multiplier = 0;
            return false;
        }

        multiplier = calculate(new CalculatedVarMirrorContext
        {
            Simulator = simulator,
            Card = card,
            Target = target
        });
        return true;
    }

    private static decimal HandleAnguish(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.Entries
            .OfType<CardGeneratedEntry>()
            .Count(entry => entry.Creator == context.Owner && entry.Card is Sadness);
        count += context.History.OfType<CombatPredictionCardGeneratedEntry>()
            .Count(entry => entry.Creator == context.Owner && entry.Card.Preview is Sadness);
        return count;
    }

    private static decimal HandleAshenStrike(CalculatedVarMirrorContext context) =>
        context.OwnerState.ExhaustPile.Cards.Count;

    private static decimal HandleBarrage(CalculatedVarMirrorContext context) =>
        context.OwnerState.OrbQueue.Orbs.Count;

    private static decimal HandleBeatIntoShape(CalculatedVarMirrorContext context) =>
        CountPoweredHitsThisTurn(context, dealer => dealer == context.Owner.Creature);

    private static decimal HandleBully(CalculatedVarMirrorContext context) =>
        context.Target is { } target ? context.State.GetPowerAmount<VulnerablePower>(target) : 0;

    private static decimal HandleCrescentSpear(CalculatedVarMirrorContext context) =>
        context.OwnerState.AllCards.Count(card => card.Preview.CanonicalStarCost >= 0 || card.Preview.HasStarCostX);

    private static decimal HandleDeathMarch(CalculatedVarMirrorContext context)
    {
        var count = context.History.LiveEntriesThisTurn<CardDrawnEntry>()
            .Count(entry => entry.Actor == context.Owner.Creature && !entry.FromHandDraw);
        count += context.History.EntriesThisTurn<CombatPredictionCardDrawnEntry>()
            .Count(entry => entry.Actor == context.Owner.Creature && !entry.FromHandDraw);
        return count;
    }

    private static decimal HandleFinisher(CalculatedVarMirrorContext context) =>
        context.History.CardPlaysFinishedThisTurn.Count(play =>
            play.Player == context.Owner && play.Card.Type == CardType.Attack);

    private static decimal HandleFlechettes(CalculatedVarMirrorContext context) =>
        context.OwnerState.Hand.Cards.Count(card => card.Preview.Type == CardType.Skill);

    private static decimal HandleGangUp(CalculatedVarMirrorContext context)
    {
        var owner = context.Owner.Creature;
        return CountPoweredHitsThisTurn(context, dealer => dealer != owner && dealer.Side == owner.Side);
    }

    private static decimal HandleGoldAxe(CalculatedVarMirrorContext context) =>
        CombatManager.Instance.History.CardPlaysFinished.Count() +
        context.History.Count<CombatPredictionCardPlayFinishedEntry>();

    private static decimal HandleHelixDrill(CalculatedVarMirrorContext context)
    {
        var history = context.History;
        var spent = history.LiveEntriesThisTurn<EnergySpentEntry>()
            .Where(entry => entry.Actor.Player == context.Owner)
            .Sum(entry => entry.Amount);
        spent += history.EntriesThisTurn<CombatPredictionEnergySpentEntry>()
            .Where(entry => entry.Player == context.Owner)
            .Sum(entry => entry.Amount);

        var currentPlay = history.CardPlaysStartedThisTurn.LastOrDefault(play =>
            play.Player == context.Owner && context.Card.References(play.Card));
        if (currentPlay != null && !history.CardPlaysFinishedThisTurn.Contains(currentPlay))
        {
            spent -= currentPlay.Resources.EnergySpent;
        }

        return spent;
    }

    private static decimal HandleLunarBlast(CalculatedVarMirrorContext context) =>
        context.History.CardPlaysFinishedThisTurn.Count(play =>
            play.Player == context.Owner && play.Card.Type == CardType.Skill);

    private static decimal HandleMimic(CalculatedVarMirrorContext context) =>
        context.Target is { } target ? context.State.GetCreature(target).Block : 0;

    private static decimal HandleMindBlast(CalculatedVarMirrorContext context) =>
        context.OwnerState.DrawPile.Cards.Count;

    private static decimal HandleMirage(CalculatedVarMirrorContext context) =>
        context.State.Enemies
            .Where(enemy => context.State.GetCreature(enemy).IsAlive)
            .Sum(context.State.GetPowerAmount<PoisonPower>);

    private static decimal HandleMurder(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.Entries
            .OfType<CardDrawnEntry>()
            .Count(entry => entry.Actor == context.Owner.Creature);
        count += context.History.OfType<CombatPredictionCardDrawnEntry>()
            .Count(entry => entry.Actor == context.Owner.Creature);
        return count;
    }

    // Gold changes during combat are outside the simulation, so this uses the starting balance.
    private static decimal HandleMyShinies(CalculatedVarMirrorContext context) =>
        context.Owner.Gold / context.PreviewCard.DynamicVars.Gold.BaseValue;

    private static decimal HandleNoEscape(CalculatedVarMirrorContext context)
    {
        var doom = context.Target is { } target ? context.State.GetPowerAmount<DoomPower>(target) : 0;
        return Math.Floor(doom / context.PreviewCard.DynamicVars[NoEscape._doomThresholdKey].BaseValue);
    }

    private static decimal HandlePerfectedStrike(CalculatedVarMirrorContext context) =>
        context.OwnerState.AllCards.Count(card => card.Preview.Tags.Contains(CardTag.Strike));

    private static decimal HandlePreciseCut(CalculatedVarMirrorContext context) =>
        -context.OwnerState.Hand.Cards.Count(card => card != context.Card);

    private static decimal HandlePullFromBelow(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.CardPlaysFinished
            .Count(entry => entry.CardPlay.Player == context.Owner && entry.WasEthereal);
        count += context.History.OfType<CombatPredictionCardPlayFinishedEntry>()
            .Count(entry => entry.CardPlay.Player == context.Owner && entry.WasEthereal);
        return count;
    }

    private static decimal HandleRadiate(CalculatedVarMirrorContext context)
    {
        var stars = context.History.LiveEntriesThisTurn<StarsModifiedEntry>()
            .Where(entry => entry.Actor == context.Owner.Creature && entry.Amount > 0)
            .Sum(entry => entry.Amount);
        stars += context.History.EntriesThisTurn<CombatPredictionStarsModifiedEntry>()
            .Where(entry => entry.Player == context.Owner && entry.Amount > 0)
            .Sum(entry => entry.Amount);
        return stars;
    }

    private static decimal HandleRattle(CalculatedVarMirrorContext context)
    {
        var osty = context.State.GetOsty(context.Owner)?.Creature;
        var count = context.History.LiveEntriesThisTurn<CreatureAttackedEntry>()
            .Count(entry => entry.Actor == osty);
        count += context.History.EntriesThisTurn<CombatPredictionCreatureAttackedEntry>()
            .Count(entry => entry.Attacker == osty);
        return 1 + count;
    }

    private static decimal HandleRend(CalculatedVarMirrorContext context)
    {
        if (context.Target is not { } target)
        {
            return 0;
        }

        return context.State.GetPowers(target).Count(power =>
            power is not ITemporaryPower &&
            power.GetTypeForAmount(context.State.GetPowerAmount(power)) == PowerType.Debuff);
    }

    private static decimal HandleSacrifice(CalculatedVarMirrorContext context) =>
        3m * OstyMaxHp(context);

    private static decimal HandleSoulStorm(CalculatedVarMirrorContext context) =>
        context.OwnerState.ExhaustPile.Cards.Count(card => card.Preview is Soul);

    private static decimal HandleSovereignBlade(CalculatedVarMirrorContext context) =>
        context.State.GetPowerAmount<ParryPower>(context.Owner.Creature);

    private static decimal HandleSqueeze(CalculatedVarMirrorContext context) =>
        context.OwnerState.AllCards.Count(card =>
            card != context.Card && card.Preview.Tags.Contains(CardTag.OstyAttack));

    private static decimal HandleStack(CalculatedVarMirrorContext context) =>
        context.OwnerState.DiscardPile.Cards.Count;

    private static decimal HandleSupermassive(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.Entries
            .OfType<CardGeneratedEntry>()
            .Count(entry => entry.Creator == context.Owner);
        count += context.History.OfType<CombatPredictionCardGeneratedEntry>()
            .Count(entry => entry.Creator == context.Owner);
        return count;
    }

    private static decimal HandleTearAsunder(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.Entries
            .OfType<DamageReceivedEntry>()
            .Count(entry => entry.Receiver == context.Owner.Creature && entry.Result.UnblockedDamage > 0);
        count += context.History.OfType<CombatPredictionDamageReceivedEntry>()
            .Count(entry => entry.Receiver == context.Owner.Creature && entry.Result.UnblockedDamage > 0);
        return 1 + count;
    }

    private static decimal HandleTheTower(CalculatedVarMirrorContext context) =>
        context.Owner.RunState.TotalFloor;

    private static decimal HandleTimesUp(CalculatedVarMirrorContext context) =>
        context.Target is { } target ? context.State.GetPowerAmount<DoomPower>(target) : 0;

    private static decimal HandleUnleash(CalculatedVarMirrorContext context) =>
        context.State.GetOsty(context.Owner) is { IsAlive: true } osty ? osty.CurrentHp : 0;

    private static decimal HandleVoltaic(CalculatedVarMirrorContext context)
    {
        var count = CombatManager.Instance.History.Entries
            .OfType<OrbChanneledEntry>()
            .Count(entry => entry.Actor.Player == context.Owner && entry.Orb is LightningOrb);
        count += context.History.OfType<CombatPredictionOrbChanneledEntry>()
            .Count(entry => entry.Orb.Owner == context.Owner && entry.Orb is LightningOrb);
        return count;
    }

    private static decimal HandleWahSymphony(CalculatedVarMirrorContext context) =>
        context.OwnerState.AllCards.Count(card =>
            card.Preview.Tags.Contains(CardTag.Cho) || card.Preview.Tags.Contains(CardTag.Ki));

    private static decimal OwnerBlock(CalculatedVarMirrorContext context) =>
        context.State.GetCreature(context.Owner.Creature).Block;

    private static decimal OrbTypeCount(CalculatedVarMirrorContext context) =>
        context.OwnerState.OrbQueue.Orbs.Select(orb => orb.Id).Distinct().Count();

    private static decimal MelodyCount(CalculatedVarMirrorContext context) =>
        MelodyMirrors.MelodyCount(context.Simulator, context.Owner);

    private static decimal OstyMaxHp(CalculatedVarMirrorContext context) =>
        context.State.GetOsty(context.Owner) is { IsAlive: true } osty ? osty.MaxHp : 0;

    private static int CountPoweredHitsThisTurn(
        CalculatedVarMirrorContext context,
        Func<Creature, bool> matchesDealer)
    {
        var count = context.History.LiveEntriesThisTurn<DamageReceivedEntry>()
            .Count(entry => Matches(entry.Receiver, entry.Dealer, entry.Result.Props));
        count += context.History.EntriesThisTurn<CombatPredictionDamageReceivedEntry>()
            .Count(entry => Matches(entry.Receiver, entry.Dealer, entry.Result.Props));
        return count;

        bool Matches(Creature receiver, Creature? dealer, ValueProp props) =>
            receiver == context.Target && dealer != null && props.IsPoweredAttack() && matchesDealer(dealer);
    }
}

internal sealed class CalculatedVarMirrorContext : CombatCardMirrorContext
{
    public required Creature? Target { get; init; }

    public Player Owner => PreviewCard.Owner;

    public SimPlayerCombatState OwnerState => State.GetPlayerCombatState(Owner);
}
