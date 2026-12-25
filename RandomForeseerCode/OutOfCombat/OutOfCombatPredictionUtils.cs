using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Mirrors;

namespace RandomForeseer.OutOfCombat;

internal static class OutOfCombatPredictionUtils
{
    public static IReadOnlyList<CardModel> PredictDistinctDeckTransformResults(
        Player player,
        Rng realRng,
        int rngCounterOffset = 0,
        IEnumerable<CardModel>? extraTransformableCards = null)
    {
        return PileType.Deck.GetPile(player).Cards
            .Concat(extraTransformableCards ?? [])
            .Where(card => card.Type != CardType.Quest && card.IsTransformable)
            .Select(card =>
            {
                var rng = realRng.Clone();
                if (rngCounterOffset != 0)
                {
                    rng.Advance(rngCounterOffset);
                }

                return TransformPrediction.PredictResult(card, rng, isInCombat: false);
            })
            .DistinctBy(card => card.Id)
            .ToList();
    }

    public static IReadOnlyList<IReadOnlyList<CardModel>> PredictDistinctDeckTransformResultBundles(
        Player player,
        Rng realRng,
        int transformCount,
        IEnumerable<CardModel>? extraTransformableCards = null)
    {
        return Enumerable.Range(0, transformCount)
            .Select(slot => PredictDistinctDeckTransformResults(
                player,
                realRng,
                rngCounterOffset: slot,
                extraTransformableCards))
            .ToList();
    }

    public static void FastForwardDeckTransforms(RunPredictionContext context, int transformCount)
    {
        transformCount = Math.Min(
            transformCount,
            PileType.Deck.GetPile(context.Player).Cards
                .Count(card => card.Type != CardType.Quest && card.IsTransformable));
        context.Rng.Transformations.Advance(transformCount);
    }

    public static CardCreationOptions CreateCharacterCardRewardOptions(Player player)
    {
        return new CardCreationOptions(
                [player.Character.CardPool],
                CardCreationSource.Other,
                CardRarityOddsType.RegularEncounter)
            .WithFlags(CardCreationFlags.IsCardReward);
    }

    public static CardCreationOptions CreateMonsterCombatCardRewardOptions(Player player)
    {
        // StS2 v0.108.0 marks generated combat card rewards with IsFromCombat; Lasting Candy now gates on it.
        return CardCreationOptions.ForRoom(player, RoomType.Monster)
            .WithFlags(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat);
    }

    public static IReadOnlyList<IReadOnlyList<CardModel>> PredictCardRewardBundles(
        Player player,
        int rewardCount,
        int optionCount,
        Func<CardCreationOptions> optionsFactory)
    {
        // TODO: Migrate this to accept RunPredictionContext as a parameter.
        var context = new RunPredictionContext(player);

        return Enumerable.Range(0, rewardCount)
            .Select(_ => CardRewardPrediction.PredictCards(
                context,
                optionCount,
                optionsFactory().WithFlags(CardCreationFlags.IsCardReward)))
            .ToList();
    }

    public static IReadOnlyList<CardModel> PredictUpgradedDeckCards(
        Player player,
        int count,
        Func<CardModel, bool> filter,
        Rng? rng = null)
    {
        rng ??= player.PlayerRng.NonCombatGeneration.Clone();

        return PileType.Deck.GetPile(player).Cards
            .Where(filter)
            .ToList()
            .StableShuffle(rng)
            .Take(count)
            .Select(CardPreviewUtils.CreateUpgradedCard)
            .ToList();
    }

    public static IReadOnlyList<CardModel> PredictUpgradedDeckCardsByNextItem(
        Player player,
        int count,
        Func<CardModel, bool> filter,
        Rng rng)
    {
        var candidates = PileType.Deck.GetPile(player).Cards
            .Where(filter)
            .ToList();
        var cards = new List<CardModel>();

        for (var i = 0; i < count && candidates.Count > 0; i++)
        {
            var card = rng.NextItem(candidates);
            if (card == null)
            {
                break;
            }

            candidates.Remove(card);
            cards.Add(CardPreviewUtils.CreateUpgradedCard(card));
        }

        return cards;
    }

    public static IReadOnlyList<CardModel> PredictDowngradedDeckCardsByNextItem(
        Player player,
        int count,
        Func<CardModel, bool> filter,
        Rng rng)
    {
        var candidates = PileType.Deck.GetPile(player).Cards
            .Where(filter)
            .ToList();
        var cards = new List<CardModel>();

        for (var i = 0; i < count && candidates.Count > 0; i++)
        {
            var card = rng.NextItem(candidates);
            if (card == null)
            {
                break;
            }

            candidates.Remove(card);
            var preview = (CardModel)card.MutableClone();
            preview.DowngradeInternal();
            cards.Add(preview);
        }

        return cards;
    }

    public static IReadOnlyList<CardModel> PredictCurses(RunPredictionContext context, int count, Rng? rng = null)
    {
        rng ??= context.Rng.NonCombatGeneration;

        var availableCurses = context.Player.GetUnlockedCurseCards()
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();
        var curses = new List<CardModel>(count);

        for (var i = 0; i < count; i++)
        {
            var card = rng.NextItem(availableCurses);
            if (card == null)
            {
                break;
            }

            availableCurses.Remove(card);
            curses.Add(card);
        }

        return curses;
    }

    public static IReadOnlyList<IHoverTip> UniformPotionTips(EventModel source, PotionRarity? rarity = null)
    {
        var player = source.Owner!;
        // These events sample the unlocked pool directly, without a rarity roll.
        var options = PotionFactory.GetPotionOptions(player);
        if (rarity != null)
        {
            options = options.Where(potion => potion.Rarity == rarity);
        }

        var candidates = options.ToArray();
        if (candidates.Length == 0)
        {
            return [];
        }

        var context = new RunPredictionContext(player);
        var decision = context.DecisionProviders?.Invoke(
            new UniformPotionContext(source, candidates),
            static (provider, draw) => provider.PickUniformPotion(draw)) ?? default;

        var potion = decision.Kind switch
        {
            DecisionKind.Handled => decision.Value,
            DecisionKind.Unsupported => null,
            _ => context.Rng.Rewards.NextItem(candidates)
        };

        return potion == null
            ? []
            : [PredictionHoverTipFactory.Potion(PotionFactoryMirrors.CreatePreview(potion))];
    }

    public static RelicGrabBag Clone(this RelicGrabBag grabBag)
    {
        return RelicGrabBag.FromSerializable(grabBag.ToSerializable());
    }

    public static IReadOnlyList<RelicModel> PredictRelicRewards(Player player, int count)
    {
        return PredictRelicRewards(player, count, player.PlayerRng.Rewards.Clone());
    }

    public static IReadOnlyList<RelicModel> PredictRelicRewards(Player player, int count, Rng rng)
    {
        var grabBag = player.RelicGrabBag.Clone();
        var relics = new List<RelicModel>();

        for (var i = 0; i < count; i++)
        {
            var rarity = RelicFactory.RollRarity(rng);
            relics.Add(grabBag.PullFromFront(rarity, player.RunState) ?? RelicFactory.FallbackRelic);
        }

        return relics;
    }

    public static IReadOnlyList<RelicModel> PredictRelicRewards(
        Player player,
        IEnumerable<RelicRarity> rarities,
        Func<RelicModel, bool>? filter = null)
    {
        var grabBag = player.RelicGrabBag.Clone();
        return rarities
            .Select(rarity => grabBag.PullFromFront(rarity, filter ?? (_ => true), player.RunState) ?? RelicFactory.FallbackRelic)
            .ToList();
    }

    public static IReadOnlyList<RelicModel> PredictRelicRewards(RunPredictionContext context, int count)
    {
        var relics = new List<RelicModel>(count);
        for (var i = 0; i < count; i++)
        {
            var rarity = RelicFactory.RollRarity(context.Rng.Rewards);
            relics.Add(context.RelicGrabBag.PullFromFront(rarity, context.RunState) ?? RelicFactory.FallbackRelic);
        }

        return relics;
    }

    public static IReadOnlyList<IHoverTip> RelicTipsWithPickup(Player player, IReadOnlyList<RelicModel> relics)
    {
        var tips = relics.ToPredictionHoverTips().ToList();
        foreach (var relic in relics)
        {
            // TODO: Add a context-based overload once relic pickup prediction is fully
            // migrated to RunPredictionContext, so callers with advanced prediction state
            // can preserve Rewards/Niche/odds/deck changes through pickup effects.
            tips.AddRange(RelicPickupPrediction.GetHoverTips(player, relic));
        }

        return tips;
    }

    public static void FastForwardMonsterRoomRewards(RunPredictionContext context)
    {
        // Normal monster rewards are generated before event-specific follow-up rewards.
        // Mirrors RewardsSet.GenerateWithoutOffering up through the normal CardReward.
        FastForwardBeforeMonsterCardReward(context);

        var options = CreateMonsterCombatCardRewardOptions(context.Player);
        _ = CardRewardPrediction.PredictCards(context, 3, options);
    }

    public static void FastForwardBeforeMonsterCardReward(RunPredictionContext context)
    {
        // RewardsSet decides whether to offer a potion before populating gold and then the optional potion.
        var shouldAddPotionReward = PotionRewardOddsMirrors.Roll(context, RoomType.Monster);

        _ = context.Rng.Rewards.NextInt(1);
        if (shouldAddPotionReward)
        {
            _ = PotionRewardPrediction.PickPotion(context);
        }
    }
}
