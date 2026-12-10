using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class CardGenerationCardMirrors
{
    public static void AbundanceOnPlay(Abundance card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.Type == CardType.Power)
            .GetDistinctForCombat(card.Owner, 3, context.Rng.CombatCardGeneration)
            .Select(candidate => candidate.Upgrade())
            .ToList();

        RecordOptions(context, cards);
    }

    public static void BundleOfJoyOnPlay(BundleOfJoy card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedColorlessCards()
            .GetDistinctForCombat(
                card.Owner,
                card.DynamicVars.Cards.IntValue,
                context.Rng.CombatCardGeneration)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void BlotOutTheSkyOnPlay(BlotOutTheSky card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCards(ModelDb.CardPool<FoolCardPool>())
            .Where(candidate => candidate.Tags.Contains(CardTag.Shoot))
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisTurn())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void CaptureSpiritOnPlay(CaptureSpirit card, CardOnPlayMirrorContext context)
    {
        context.Simulator.Damage(
            [context.Target],
            card.DynamicVars.Damage,
            card.Owner.Creature,
            context.Card,
            context.CardPlay);

        context.Simulator.CreateAndAddGeneratedCardsToCombat<Soul>(
            card.Owner,
            PileType.Draw,
            card.DynamicVars.Cards.IntValue,
            card.Owner,
            CardPilePosition.Random);
    }

    public static void DistractionOnPlay(Distraction card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.Type == CardType.Skill)
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisTurn())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void DiscoveryOnPlay(Discovery card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .GetDistinctForCombat(card.Owner, 3, context.Rng.CombatCardGeneration)
            .ToList();

        RecordOptions(context, cards);
    }

    public static void InfernalBladeOnPlay(InfernalBlade card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.Type == CardType.Attack)
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisTurn())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void JackOfAllTradesOnPlay(JackOfAllTrades card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedColorlessCards()
            .Where(candidate => candidate is not JackOfAllTrades)
            .GetDistinctForCombat(
                card.Owner,
                card.DynamicVars.Cards.IntValue,
                context.Rng.CombatCardGeneration)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void JackpotOnPlay(Jackpot card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.EnergyCost is { Canonical: 0, CostsX: false })
            .GetForCombat(
                card.Owner,
                card.DynamicVars.Cards.IntValue,
                context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void LargesseOnPlay(Largesse card, CardOnPlayMirrorContext context)
    {
        var targetPlayer = context.TargetPlayer;
        var cards = targetPlayer.GetUnlockedColorlessCards()
            .GetDistinctForCombat(targetPlayer, 1, context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void MadScienceChaosOnPlay(MadScience card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);

        var cards = card.Owner.GetUnlockedCharacterCards()
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisTurn())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void ManifestAuthorityOnPlay(ManifestAuthority card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);

        var cards = card.Owner.GetUnlockedColorlessCards()
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void MetamorphosisOnPlay(Metamorphosis card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.Type == CardType.Attack)
            .GetForCombat(
                card.Owner,
                card.DynamicVars.Cards.IntValue,
                context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisCombat())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(
            cards,
            PileType.Draw,
            card.Owner,
            CardPilePosition.Random);
    }

    public static void QuasarOnPlay(Quasar card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedColorlessCards()
            .GetDistinctForCombat(
                card.Owner,
                3,
                context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        RecordOptions(context, cards);
    }

    public static void SplashOnPlay(Splash card, CardOnPlayMirrorContext context)
    {
        var pools = card.Owner.UnlockState.CharacterCardPools.ToList();
        if (pools.Count > 1)
        {
            pools.Remove(card.Owner.Character.CardPool);
        }

        var cards = pools
            .SelectMany(card.Owner.GetUnlockedCards)
            .Where(candidate => candidate.Type == CardType.Attack)
            .GetDistinctForCombat(card.Owner, 3, context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        RecordOptions(context, cards);
    }

    public static void StokeOnPlay(Stoke card, CardOnPlayMirrorContext context)
    {
        var cardsToExhaust = context.OwnerState.Hand.Cards.ToList();
        foreach (var cardToExhaust in cardsToExhaust)
        {
            context.Simulator.Exhaust(cardToExhaust);
        }

        var cards = card.Owner.GetUnlockedCharacterCards()
            .GetForCombat(card.Owner, cardsToExhaust.Count, context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void TheHierophantOnPlay(TheHierophant card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedColorlessCards()
            .GetDistinctForCombat(card.Owner, card.DynamicVars.Cards.IntValue, context.Rng.CombatCardGeneration)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void TheLoversOnPlay(TheLovers card, CardOnPlayMirrorContext context)
    {
        var pools = card.Owner.UnlockState.CharacterCardPools.ToList();
        if (pools.Count > 1)
        {
            pools.Remove(card.Owner.Character.CardPool);
        }

        var count = CardPile.MaxCardsInHand - context.OwnerState.Hand.Cards.Count;
        var cards = pools
            .SelectMany(card.Owner.GetUnlockedCards)
            .GetForCombat(card.Owner, count, context.Rng.CombatCardGeneration)
            .UpgradeIf(card.IsUpgraded)
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    public static void TheSunOnPlay(TheSun card, CardOnPlayMirrorContext context)
    {
        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        context.Simulator.GainEnergy(card.Owner, card.DynamicVars.Energy.IntValue);
        context.Simulator.AddToCombat<Soot>(card.Owner.Creature, PileType.Draw, 2, card.Owner, CardPilePosition.Random);
    }

    public static void WhiteNoiseOnPlay(WhiteNoise card, CardOnPlayMirrorContext context)
    {
        var cards = card.Owner.GetUnlockedCharacterCards()
            .Where(candidate => candidate.Type == CardType.Power)
            .GetDistinctForCombat(card.Owner, 1, context.Rng.CombatCardGeneration)
            .Select(generatedCard => generatedCard.SetToFreeThisTurn())
            .ToList();

        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, card.Owner);
    }

    private static void RecordOptions(CardOnPlayMirrorContext context, IReadOnlyList<PredictedCard> cards)
    {
        if (cards.Count == 0)
        {
            return;
        }

        context.Simulator.History.CardGenerationOptions(cards);
        // Vanilla next asks the player to choose an option. Record the deterministic options first,
        // then mark the unresolved choice so replayed or nested results inherit the uncertainty.
        context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
    }
}
