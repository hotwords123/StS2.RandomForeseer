using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

// Card-specific entry points that do not currently share a dedicated effect group.
internal static class MiscCardMirrors
{
    public static void AlchemizeOnPlay(Alchemize card, CardOnPlayMirrorContext context)
    {
        var player = card.Owner;
        var selection = new RandomPotionContext(card, player, PotionFactoryMirrors.GetInCombatOptions(player));
        context.Simulator.TryProcureRandomPotion(selection, context.Rng.CombatPotionGeneration);
    }

    public static void MadScienceOnPlay(MadScience card, CardOnPlayMirrorContext context)
    {
        switch (card)
        {
            case { TinkerTimeType: CardType.Attack, TinkerTimeRider: TinkerTime.RiderEffect.Sapping }:
                PowerApplicationCardMirrors.MadScienceSappingOnPlay(card, context);
                break;

            case { TinkerTimeType: CardType.Attack, TinkerTimeRider: TinkerTime.RiderEffect.Violence }:
                MultiHitAttackCardMirrors.MadScienceViolenceOnPlay(card, context);
                break;

            case { TinkerTimeType: CardType.Attack, TinkerTimeRider: TinkerTime.RiderEffect.Choking }:
                context.AttackSingle();
                context.ApplyPower<StranglePower>(
                    context.Target,
                    card.DynamicVars[MadScience.chokingDamageKey].BaseValue);
                break;

            case { TinkerTimeType: CardType.Skill, TinkerTimeRider: TinkerTime.RiderEffect.Energized }:
                context.GainBlock(card.Owner.Creature);
                context.Simulator.GainEnergy(card.Owner, card.DynamicVars[MadScience.energizedEnergyKey].IntValue);
                break;

            case { TinkerTimeType: CardType.Skill, TinkerTimeRider: TinkerTime.RiderEffect.Chaos }:
                CardGenerationCardMirrors.MadScienceChaosOnPlay(card, context);
                break;

            case { TinkerTimeType: CardType.Skill, TinkerTimeRider: TinkerTime.RiderEffect.Wisdom }:
                CardDrawCardMirrors.MadScienceWisdomOnPlay(card, context);
                break;

            case { TinkerTimeType: CardType.Power, TinkerTimeRider: TinkerTime.RiderEffect.Expertise }:
                context.ApplyPower<StrengthPower>(
                    card.Owner.Creature,
                    card.DynamicVars[MadScience.expertiseStrengthKey].BaseValue);
                context.ApplyPower<DexterityPower>(
                    card.Owner.Creature,
                    card.DynamicVars[MadScience.expertiseDexterityKey].BaseValue);
                break;

            case { TinkerTimeType: CardType.Power, TinkerTimeRider: TinkerTime.RiderEffect.Curious }:
                context.ApplyPower<CuriousPower>(
                    card.Owner.Creature,
                    card.DynamicVars[MadScience.curiousReductionKey].BaseValue);
                break;

            case { TinkerTimeType: CardType.Power, TinkerTimeRider: TinkerTime.RiderEffect.Improvement }:
                context.ApplyPower<ImprovementPower>(card.Owner.Creature, 1m);
                break;

            default:
                context.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                break;
        }
    }

    public static void SecondWindOnPlay(SecondWind card, CardOnPlayMirrorContext context)
    {
        var cardsToExhaust = context.OwnerState.Hand.Cards
            .Where(predicted => predicted.Preview.Type != CardType.Attack)
            .ToArray();

        foreach (var cardToExhaust in cardsToExhaust)
        {
            context.Simulator.Exhaust(cardToExhaust);
            context.GainBlock(card.Owner.Creature);
        }
    }

    public static void ShadowStepOnPlay(ShadowStep card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.Hand.Cards.ToArray();
        context.Simulator.Discard(cards);
        context.ApplyPower<ShadowStepPower>(card.Owner.Creature, 1m);
    }

    public static void StormOfSteelOnPlay(StormOfSteel card, CardOnPlayMirrorContext context)
    {
        var cards = context.OwnerState.Hand.Cards.ToArray();
        context.Simulator.Discard(cards);

        // Shiv.CreateInHand checks for combat ending.
        if (context.Simulator.IsOverOrEnding)
        {
            return;
        }

        var shivs = context.Simulator.CreateAndAddGeneratedCardsToCombat<Shiv>(
            card.Owner,
            PileType.Hand,
            cards.Length,
            card.Owner);
        if (card.IsUpgraded)
        {
            foreach (var shiv in shivs)
            {
                context.Simulator.Upgrade(shiv.CardAdded);
            }
        }
    }
}
