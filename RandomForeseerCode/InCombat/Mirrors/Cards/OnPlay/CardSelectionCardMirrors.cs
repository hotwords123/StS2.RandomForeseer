using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class CardSelectionCardMirrors
{
    public static void AnointedOnPlay(Anointed card, CardOnPlayMirrorContext context)
    {
        var count = CardPile.MaxCardsInHand - context.OwnerState.Hand.Cards.Count;
        // TakeRandom shuffles the candidates even when the hand has no room.
        var cardsToAdd = context.OwnerState.DrawPile.Cards
            .Where(predictedCard => predictedCard.Preview.Rarity is CardRarity.Rare)
            .TakeRandom(count, context.Rng.CombatCardSelection)
            .ToList();
        if (cardsToAdd.Count == 0)
        {
            return;
        }

        context.Simulator.History.CardsSelected(cardsToAdd);
        context.Simulator.AddToPile(cardsToAdd, PileType.Hand);
    }

    public static void BeatDownOnPlay(BeatDown card, CardOnPlayMirrorContext context)
    {
        var selectedCards = context.OwnerState.DiscardPile.Cards
            .Where(predictedCard =>
                predictedCard.Preview.Type == CardType.Attack &&
                !predictedCard.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
            .ToList()
            .StableShuffle(context.Rng.CombatCardSelection)
            .Take(card.DynamicVars.Cards.IntValue)
            .ToList();
        if (selectedCards.Count == 0)
        {
            return;
        }

        context.Simulator.History.CardsSelected(selectedCards);

        foreach (var selectedCard in selectedCards)
        {
            if (context.Simulator.IsOverOrEnding)
            {
                break;
            }

            Creature? target = null;
            if (selectedCard.Preview.TargetType == TargetType.AnyEnemy)
            {
                // BeatDown.OnPlay resolves this target before CardCmd.AutoPlay checks whether the
                // selected card can play, so preserve that CombatTargets RNG consumption order.
                target = context.Simulator.SelectRandomTarget(context.State.HittableEnemies, out var omitted);
                if (omitted)
                {
                    context.Simulator.MoveToResultPileWithoutPlaying(selectedCard);
                    continue;
                }
            }

            context.Simulator.AutoPlay(selectedCard, target);
        }
    }

    public static void CatastropheOnPlay(Catastrophe card, CardOnPlayMirrorContext context)
    {
        for (var i = 0; i < card.DynamicVars.Cards.IntValue; i++)
        {
            var drawPileCards = context.OwnerState.DrawPile.Cards;
            var selectedCard = drawPileCards
                .Where(predictedCard =>
                    !predictedCard.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
                .ToList()
                .StableShuffle(context.Rng.CombatCardSelection)
                .FirstOrDefault();

            selectedCard ??= drawPileCards
                .ToList()
                .StableShuffle(context.Rng.CombatCardSelection)
                .FirstOrDefault();

            if (selectedCard is null)
            {
                // Both shuffles consume RNG on empty piles in every remaining iteration.
                continue;
            }

            context.Simulator.History.CardsSelected([selectedCard]);
            context.Simulator.AutoPlay(selectedCard);
        }
    }

    public static void CinderOnPlay(Cinder card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        if (SelectRandomHandCard(context, static _ => true) is { } selectedCard)
        {
            context.Simulator.History.CardsSelected([selectedCard]);
            context.Simulator.Exhaust(selectedCard);
        }
    }

    public static void ChoChorusOnPlay(ChoChorus card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);

        var cards = context.OwnerState.Hand.Cards
            .Where(predictedCard =>
                predictedCard.Preview.Tags.Contains(CardTag.Wah) ||
                predictedCard.Preview.Tags.Contains(CardTag.Ki))
            .ToArray();

        foreach (var predictedCard in cards)
        {
            context.Simulator.AutoPlay(predictedCard);
        }
    }

    public static void KiChantOnPlay(KiChant card, CardOnPlayMirrorContext context)
    {
        var count = card.DynamicVars.Cards.IntValue;
        var drawPile = context.OwnerState.DrawPile;
        if (drawPile.Cards.Count == 0)
        {
            if (!context.OwnerState.DiscardPile.IsEmpty)
            {
                context.Simulator.Shuffle(card.Owner);
            }
        }
        else if (drawPile.Cards.Count < count && !context.OwnerState.DiscardPile.IsEmpty)
        {
            var alreadyInDraw = drawPile.Cards.ToArray();
            context.Simulator.Shuffle(card.Owner);
            context.Simulator.AddToPile(
                alreadyInDraw.Where(predictedCard => predictedCard.GetPile(context.State) == drawPile)
                    .Reverse()
                    .ToArray(),
                drawPile,
                CardPilePosition.Top);
        }

        var topCards = drawPile.Cards.Take(count).ToArray();
        if (topCards.Length == 0)
        {
            return;
        }

        context.History.CardsSelected(topCards);

        if (topCards.Length == 1)
        {
            context.Simulator.AddToPile(topCards, PileType.Hand);
        }
        else
        {
            context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
            context.Simulator.AddToPile(topCards, PileType.Discard);
        }
    }

    public static void TheDevilOnPlay(TheDevil card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.Hand.Cards.ToArray();
        foreach (var predictedCard in cards)
        {
            context.Simulator.Exhaust(predictedCard);
        }

        context.Simulator.AutoPlayFromDrawPile(
            card.Owner,
            cards.Length,
            CardPilePosition.Top,
            cardModification: card.IsUpgraded ? predictedCard => context.Simulator.Upgrade(predictedCard) : null);
    }

    public static void DrainPowerOnPlay(DrainPower card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var cardsToUpgrade = context.OwnerState.DiscardPile.Cards
            .Where(predictedCard => predictedCard.Preview.IsUpgradable)
            .TakeRandom(card.DynamicVars.Cards.IntValue, context.Rng.CombatCardSelection)
            .ToList();
        if (cardsToUpgrade.Count == 0)
        {
            return;
        }

        foreach (var cardToUpgrade in cardsToUpgrade)
        {
            context.Simulator.Upgrade(cardToUpgrade);
        }

        context.Simulator.History.CardsSelected(cardsToUpgrade);
    }

    public static void HiddenGemOnPlay(HiddenGem card, CardOnPlayMirrorContext context)
    {
        var drawPile = context.OwnerState.DrawPile;
        if (drawPile.IsEmpty)
        {
            return;
        }

        var eligibleCards = drawPile.Cards
            .Where(predictedCard =>
                !predictedCard.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable) &&
                predictedCard.Preview.Type is not CardType.Status and not CardType.Curse &&
                predictedCard.Preview.GetEnchantedReplayCount() < 1)
            .ToList();
        var preferredCards = eligibleCards
            .Where(predictedCard =>
                predictedCard.Preview.Type is CardType.Attack or CardType.Skill or CardType.Power)
            .ToList();

        var selectedCard = context.Rng.CombatCardSelection.NextItem(
            preferredCards.Count == 0 ? eligibleCards : preferredCards);
        if (selectedCard is null)
        {
            return;
        }

        selectedCard.MutablePreview.BaseReplayCount += card.DynamicVars["Replay"].IntValue;
        context.Simulator.History.CardsSelected([selectedCard]);
    }

    public static void SeekerStrikeOnPlay(SeekerStrike card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var hasUnresolvedChoice = context.Simulator.History
            .OfType<CombatPredictionRiskEntry>()
            .Any(entry =>
                entry.Reason is PredictionRiskReason.UnresolvedPlayerChoice &&
                ReferenceEquals(entry.Trace?.Source, context.OriginalCard));
        if (hasUnresolvedChoice)
        {
            // The first unresolved choice changes the draw pile, so later replay options and their
            // CombatCardSelection RNG consumption cannot be predicted from the current shadow state.
            return;
        }

        var shuffledCards = context.OwnerState.DrawPile.Cards
            .ToList()
            .StableShuffle(context.Rng.CombatCardSelection);
        // Vanilla shuffles before FromCombatPile checks whether the selection can proceed.
        if (context.Simulator.IsEnding || context.State.GetCreature(card.Owner.Creature).IsDead)
        {
            return;
        }

        var cardOptions = shuffledCards.Take(card.DynamicVars.Cards.IntValue).ToList();
        if (cardOptions.Count == 0)
        {
            return;
        }

        context.Simulator.History.CardsSelected(cardOptions);
        if (cardOptions is [var onlyOption])
        {
            context.Simulator.AddToPile(onlyOption, PileType.Hand);
        }
        else
        {
            // Keep the options visible before recording the risk from the player's choice.
            context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
        }
    }

    public static void ThrashOnPlay(Thrash card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars.HitCount.IntValue);

        var cardToExhaust = SelectRandomHandCard(context, cardModel => cardModel.Type == CardType.Attack);
        if (cardToExhaust is null)
        {
            return;
        }

        context.Simulator.History.CardsSelected([cardToExhaust]);

        var damage = 0m;
        var dynamicVars = cardToExhaust.Preview.DynamicVars;
        if (dynamicVars.ContainsKey("CalculatedDamage"))
        {
            damage = dynamicVars.CalculatedDamage.InvokeCalculate(context.Simulator, cardToExhaust, null);
        }
        else if (dynamicVars.ContainsKey("Damage"))
        {
            damage = dynamicVars.Damage.BaseValue;
        }
        else if (dynamicVars.ContainsKey("OstyDamage"))
        {
            damage = dynamicVars.OstyDamage.BaseValue;
        }
        else
        {
            Entry.Logger.Warn(
                $"Exhausted attack card {cardToExhaust.Preview.Id.Entry} did not have an appropriate DamageVar");
        }

        damage = HookMirrors.ModifyDamage(
            context.Simulator,
            target: null,
            dealer: cardToExhaust.Preview.Owner.Creature,
            damage,
            ValueProp.Move,
            cardToExhaust,
            cardPlay: null);

        card.DynamicVars.Damage.BaseValue += damage;
        card.ExtraDamage += damage;

        context.Simulator.Exhaust(cardToExhaust);
    }

    public static void TheFoolOnPlay(TheFool card, CardOnPlayMirrorContext context)
    {
        for (var i = 0; i < card.DynamicVars.Cards.BaseValue; i++)
        {
            var handCards = context.OwnerState.Hand.Cards;
            var selectedCard = handCards
                .Where(predictedCard =>
                    !predictedCard.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
                .ToList()
                .StableShuffle(context.Rng.CombatCardSelection)
                .FirstOrDefault();

            if (selectedCard is not null)
            {
                context.Simulator.History.CardsSelected([selectedCard]);
                context.Simulator.AutoPlay(selectedCard);
            }
        }
    }

    public static void TheHermitOnPlay(TheHermit card, CardOnPlayMirrorContext context)
    {
        var hand = context.OwnerState.Hand.Cards;
        if (hand.Count > 1)
        {
            context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
        }

        var selected = hand.MinBy(static candidate => candidate.Preview.Rarity switch
        {
            CardRarity.Curse => -3,
            CardRarity.Status => -2,
            CardRarity.Quest => -1,
            var rarity => (int)rarity
        });
        if (selected is not null)
        {
            if (selected.Preview.Type == CardType.Curse)
            {
                context.Simulator.Exhaust(selected);
            }
            else
            {
                context.Simulator.Discard(selected);
            }
        }

        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
    }

    public static void TheWorldOnPlay(TheWorld card, CardOnPlayMirrorContext context)
    {
        var handCapacity = CardPile.MaxCardsInHand - context.OwnerState.Hand.Cards.Count;
        var count = Math.Max(0, Math.Min(card.DynamicVars.Cards.IntValue, handCapacity));
        var cards = context.OwnerState.DiscardPile.Cards
            .TakeRandom(count, context.Rng.CombatCardSelection)
            .ToList();

        context.Simulator.History.CardsSelected(cards);
        context.Simulator.AddToPile(cards, PileType.Hand);
    }

    public static void TrueGritOnPlay(TrueGrit card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);

        if (card.IsUpgraded)
        {
            if (context.OwnerState.Hand.Cards is [var singleCard])
            {
                context.Simulator.Exhaust(singleCard);
            }
            else if (context.OwnerState.Hand.Cards.Count > 1)
            {
                // Vanilla asks the player which hand card to exhaust. The choice and resulting
                // pile state cannot be determined during prediction.
                context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
            }
            return;
        }

        if (SelectRandomHandCard(context, static _ => true) is { } selectedCard)
        {
            context.Simulator.History.CardsSelected([selectedCard]);
            context.Simulator.Exhaust(selectedCard);
        }
    }

    public static void UproarOnPlay(Uproar card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars.HitCount.IntValue);

        var attackCards = context.OwnerState.DrawPile.Cards
            .Where(predictedCard => predictedCard.Preview.Type == CardType.Attack)
            .ToList();

        var selectedCard = attackCards
            .Where(predictedCard => !predictedCard.GetKeywords(context.Simulator).Contains(CardKeyword.Unplayable))
            .ToList()
            .StableShuffle(context.Rng.CombatCardSelection)
            .FirstOrDefault();

        selectedCard ??= attackCards
            .StableShuffle(context.Rng.CombatCardSelection)
            .FirstOrDefault();

        if (selectedCard is null)
        {
            return;
        }

        context.Simulator.History.CardsSelected([selectedCard]);
        context.Simulator.AutoPlay(selectedCard);
    }

    private static PredictedCard? SelectRandomHandCard(
        CardOnPlayMirrorContext context,
        Func<CardModel, bool> filter)
    {
        var candidates = context.OwnerState.Hand.Cards.Where(card => filter(card.Preview));
        return context.Rng.CombatCardSelection.NextItem(candidates);
    }
}
