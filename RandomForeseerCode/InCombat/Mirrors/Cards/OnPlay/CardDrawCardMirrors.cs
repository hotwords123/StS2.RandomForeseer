using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class CardDrawCardMirrors
{
    public static void CompileDriverOnPlay(CompileDriver card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        var drawCount = context.OwnerState.OrbQueue.Orbs.Select(orb => orb.Id).Distinct().Count();
        context.Simulator.Draw(card.Owner, drawCount);
    }

    public static void CalculatedGambleOnPlay(CalculatedGamble card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.Hand.Cards.ToArray();
        context.Simulator.DiscardAndDraw(cards, cards.Length);
    }

    public static void ConstellationOnPlay(Constellation card, CardOnPlayMirrorContext context)
    {
        var player = context.TargetPlayer;
        context.Simulator.Draw(player, card.DynamicVars.Cards.BaseValue);
        context.Simulator.GainEnergy(player, card.DynamicVars.Energy.IntValue);
        context.GainBlock(player.Creature);
    }

    public static void EscapePlanOnPlay(EscapePlan card, CardOnPlayMirrorContext context)
    {
        var drawnCards = context.Simulator.Draw(card.Owner, 1);
        if (drawnCards is [{ Preview.Type: CardType.Skill }])
        {
            context.GainBlock(card.Owner.Creature);
        }
    }

    public static void FetchOnPlay(Fetch card, CardOnPlayMirrorContext context)
    {
        if (card.Owner.Osty is not { } osty || context.State.GetCreature(osty).IsDead)
        {
            return;
        }

        DamageCmd.Attack(card.DynamicVars.OstyDamage.BaseValue)
            .FromOsty(card.Owner.Osty, card, context.CardPlay)
            .Targeting(context.Target)
            .Simulate(context.Simulator);

        if (!HasCardPlayFinishedThisTurn(context.Simulator, context.Card))
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void FtlOnPlay(Ftl card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        if (CountCardPlaysFinishedThisTurn(context.Simulator, card.Owner) < card.DynamicVars[Ftl._playMaxKey].IntValue)
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void HuddleUpOnPlay(HuddleUp card, CardOnPlayMirrorContext context)
    {
        var allies = context.State.GetTeammatesOf(card.Owner.Creature)
            .Where(creature => creature.IsPlayer && context.State.GetCreature(creature).IsAlive);
        foreach (var ally in allies)
        {
            context.Simulator.Draw(ally.Player!, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void ImpatienceOnPlay(Impatience card, CardOnPlayMirrorContext context)
    {
        if (context.OwnerState.Hand.Cards.All(predicted => predicted.Preview.Type != CardType.Attack))
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void KiHopOnPlay(KiHop card, CardOnPlayMirrorContext context)
    {
        var wasImpaled = ArrowCmd.CreatureIsImpaledByArrow(context.Target);
        context.AttackSingle();

        if (wasImpaled)
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void MadScienceWisdomOnPlay(MadScience card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);
        context.Simulator.Draw(card.Owner, card.DynamicVars[MadScience.wisdomCardsKey].IntValue);
    }

    public static void OptimismOnPlay(Optimism card, CardOnPlayMirrorContext context)
    {
        var cardsToExhaust = context.OwnerState.Hand.Cards
            .Where(candidate => candidate.Preview is Sadness)
            .ToArray();

        foreach (var candidate in cardsToExhaust)
        {
            context.Simulator.Exhaust(candidate);
        }

        if (cardsToExhaust.Length > 0)
        {
            context.Simulator.Draw(card.Owner, cardsToExhaust.Length);
        }
    }

    public static void PillageOnPlay(Pillage card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        while (true)
        {
            var drawnCards = context.Simulator.Draw(card.Owner, 1);
            if (drawnCards is not [{ Preview.Type: CardType.Attack }] ||
                context.OwnerState.Hand.Cards.Count >= CardPile.MaxCardsInHand)
            {
                break;
            }
        }
    }

    public static void RebootOnPlay(Reboot card, CardOnPlayMirrorContext context)
    {
        context.Simulator.MoveHandToDrawPile(card.Owner);
        context.Simulator.Shuffle(card.Owner);
        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
    }

    public static void RestlessnessOnPlay(Restlessness card, CardOnPlayMirrorContext context)
    {
        if (context.OwnerState.Hand.Cards.Any(predictedCard => predictedCard != context.Card))
        {
            return;
        }

        for (var i = 0; i < card.DynamicVars.Cards.IntValue; i++)
        {
            context.Simulator.Draw(card.Owner, 1);
        }

        context.Simulator.GainEnergy(card.Owner, card.DynamicVars.Energy.IntValue);
    }

    public static void ScrapeOnPlay(Scrape card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var cardsToDiscard = context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.IntValue)
            .Where(drawnCard =>
                drawnCard.Preview.EnergyCost.CostsX ||
                drawnCard.GetEnergyCostWithModifiers(context.Simulator) != 0)
            .ToList();
        context.Simulator.Discard(cardsToDiscard);
    }

    public static void ScrawlOnPlay(Scrawl card, CardOnPlayMirrorContext context)
    {
        var count = CardPile.MaxCardsInHand - context.OwnerState.Hand.Cards.Count;
        context.Simulator.Draw(card.Owner, count);
    }

    public static void SteadyCadenceOnPlay(SteadyCadence card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var count = card.DynamicVars.CalculationBase.BaseValue +
            card.DynamicVars.CalculationExtra.BaseValue * MelodyMirrors.MelodiesThisTurn(context.Simulator, card.Owner);
        context.Simulator.Draw(card.Owner, count);
    }

    public static void WheelOfFortuneOnPlay(WheelOfFortune card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.Hand.Cards.ToArray();
        if (cards.Length > 0)
        {
            context.Simulator.DiscardAndDraw(cards, card.DynamicVars.Cards.IntValue);
        }
        else
        {
            context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        }
    }

    public static void WrestOnPlay(Wrest card, CardOnPlayMirrorContext context)
    {
        if (!ArrowCmd.CreatureIsImpaledByPlayersArrow(context.Target, card.Owner))
        {
            return;
        }

        // ArrowCmd.DislodgeArrow would mutate arrows/powers and dispatch their lifecycle before this draw.
        context.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
    }

    private static int CountCardPlaysFinishedThisTurn(CombatPredictionSimulator simulator, Player player)
    {
        var count = CombatManager.Instance.History.CardPlaysFinished
            .Count(entry =>
                entry.HappenedThisTurn(simulator.State.CombatState) &&
                entry.CardPlay.Player == player);
        count += simulator.History.OfType<CombatPredictionCardPlayFinishedEntry>()
            .Count(entry => entry.CardPlay.Player == player);
        return count;
    }

    private static bool HasCardPlayFinishedThisTurn(CombatPredictionSimulator simulator, PredictedCard card)
    {
        var flag = CombatManager.Instance.History.CardPlaysFinished
            .Any(entry =>
                entry.HappenedThisTurn(simulator.State.CombatState) &&
                entry.CardPlay.Card == card.Original);
        flag = flag || simulator.History
            .OfType<CombatPredictionCardPlayFinishedEntry>()
            .Any(entry => entry.Card.Original == card.Original);
        return flag;
    }
}
