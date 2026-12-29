using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Blitz;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeBlitzMerchantPrediction
{
    public static bool TryPredict(
        BlitzMerchantEntry entry,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        if (entry is BlitzMerchantCardEnchantEntry or
            BlitzMerchantCardRemovalEntry or
            BlitzMerchantCardUpgradeEntry)
        {
            tips = [];
            return true;
        }

        return RunPrediction.TryWithRuntime(
            entry.Player.RunState,
            "blitz_merchant_prediction",
            entry.MerchantEntryType.ToString(),
            context =>
            {
                // Read the existing offer. Recreating a prismatic entry would roll its character again.
                Predict(context, context.GetClone(entry.Player), entry);
                return new RunPredictionProjector(ModData.Settings).Project(context.RunHistory);
            },
            out tips);
    }

    /// <summary>Mirrors the immediate results of <see cref="BlitzMerchantEntry.OnTrySelect"/>.</summary>
    private static void Predict(RunContext context, Player player, BlitzMerchantEntry entry)
    {
        // Glam, Two More Choices and Full Heal only preview the curse.
        // Glam grants it only after the player confirms an eligible target.
        if (entry is BlitzMerchantGlamEntry && !player.Deck.Cards.Any(ModelDb.Enchantment<Glam>().CanEnchant))
        {
            return;
        }

        if (entry.IsCursed)
        {
            GiveCurse(context, player);
        }

        switch (entry)
        {
            // Card rewards
            case BlitzMerchantCardRewardOfEachRarityEntry:
                OfferEachRarity(context, player);
                break;

            case BlitzMerchantCardRewardsEntry:
                var options = CreateOptions(player);
                RewardsCmdMirrors.OfferCustom(context, player, [
                    CardRewardMirrors.Create(context, options, 3, player),
                    CardRewardMirrors.Create(context, options, 3, player)
                ]);
                break;

            case BlitzMerchantColorlessCardRewardEntry:
                OfferCards(CreateOptions(player, ModelDb.CardPool<ColorlessCardPool>()));
                break;

            case BlitzMerchantEnchantedCardRewardEntry:
                OfferCards(CreateOptions(player), EnchantCard);
                break;

            case BlitzMerchantPrismaticCardRewardEntry prismatic:
                OfferCards(CreateOptions(player, prismatic._character!.CardPool));
                break;

            case BlitzMerchantRareCardRewardEntry:
                OfferCards(CreateOptions(player).WithFilter(card => card.Rarity == CardRarity.Rare));
                break;

            case BlitzMerchantUpgradedCardRewardEntry:
                OfferCards(CreateOptions(player).WithFlags(CardCreationFlags.NoUpgrades), CardCmdMirrors.Upgrade);
                break;

            case BlitzMerchantUpgradedRareCardRewardEntry:
                OfferCards(
                    CreateOptions(player).WithFilter(card => card.Rarity == CardRarity.Rare),
                    CardCmdMirrors.Upgrade);
                break;

            // Direct card grants
            case BlitzMerchantUpgradedRareCardEntry:
                AddUpgradedRareCard(context, player);
                break;

            // Deck changes
            case BlitzMerchantCardTransformEntry:
                DeckTransformPreview.TransformFromDeck(context, player, 1, player.PlayerRng.Transformations);
                break;

            case BlitzMerchantRandomCardUpgradesEntry:
                var cards = player.Deck.Cards
                    .Where(card => card.IsUpgradable)
                    .ToList()
                    .StableShuffle(player.PlayerRng.Shops)
                    .Take(2);
                foreach (var card in cards)
                {
                    CardCmdMirrors.Upgrade(context, card);
                }

                break;

            // Potion rewards
            case BlitzMerchantPotionsEntry:
                PlayerCmdMirrors.GainMaxPotionCount(context, 1, player);
                RewardsCmdMirrors.OfferCustom(context, player, [
                    PotionRewardMirrors.Create(player).SetRng(player.PlayerRng.Shops),
                    PotionRewardMirrors.Create(player).SetRng(player.PlayerRng.Shops)
                ]);
                break;

            // Relic rewards
            case BlitzMerchantRelicEntry:
                OfferRelics(context, player, 1);
                break;

            case BlitzMerchantTwoRelicsEntry:
                OfferRelics(context, player, 2);
                break;
        }

        return;

        void OfferCards(CardCreationOptions creation, Action<RunContext, CardModel>? afterGenerated = null)
        {
            var reward = CardRewardMirrors.Create(context, creation, 3, player);
            if (afterGenerated != null)
            {
                reward.AfterGenerated += () =>
                {
                    foreach (var card in reward.Cards)
                    {
                        afterGenerated(context, card);
                    }
                };
            }

            RewardsCmdMirrors.OfferCustom(context, player, [reward]);
        }
    }

    /// <summary>Mirrors <see cref="BlitzMerchantEntry.GiveCurse"/>.</summary>
    private static void GiveCurse(RunContext context, Player player)
    {
        // Blitz also filters by run eligibility and spends a Shops roll before any reward generation.
        var candidates = player.GetUnlockedCurseCards()
            .Where(card => card.CanBeGeneratedByModifiers && card.IsAllowedInRun(context.RunState))
            .OrderBy(card => card.Id);
        var curse = player.PlayerRng.Shops.NextItem(candidates)
                    ?? throw context.Unsupported("No eligible Blitz curse.");
        var card = RunStateMirrors.CreateCard(context, curse, player);
        CardPileCmdMirrors.AddToDeck(context, card, isRandom: true);
    }

    private static CardCreationOptions CreateOptions(Player player, CardPoolModel? pool = null) =>
        new CardCreationOptions(
                [pool ?? player.Character.CardPool],
                CardCreationSource.Other,
                CardRarityOddsType.Blitz)
            .WithRngOverride(player.PlayerRng.Shops);

    private static void EnchantCard(RunContext context, CardModel card)
    {
        if (card.Enchantment != null)
        {
            return;
        }

        var (enchantment, amount) = card.Owner.PlayerRng.Shops.NextItem(
            BlitzRunModel.shopEnchantmentOptions.Where(option => option.Item1.CanEnchant(card)));
        CardCmdMirrors.Enchant(context, enchantment.ToMutable(), card, amount);
    }

    private static void OfferEachRarity(RunContext context, Player player)
    {
        // Only the curse uses Shops here. All three card rewards draw from Rewards.
        List<Reward> rewards = [];
        foreach (var rarity in new[] { CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare })
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds(
                    [player.Character.CardPool],
                    card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification);
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void AddUpgradedRareCard(RunContext context, Player player)
    {
        // Direct grants bypass CardReward's IsCardReward flag and apply deck entry modifiers.
        var options = CardCreationOptions.ForNonCombatWithUniformOdds(
                [player.Character.CardPool],
                card => card.Rarity == CardRarity.Rare)
            .WithRngOverride(player.PlayerRng.Shops);
        var cards = CardFactoryMirrors.CreateForReward(context, player, 1, options);
        if (cards is [{ Card: var resultCard }, ..])
        {
            CardCmdMirrors.Upgrade(context, resultCard);
            CardPileCmdMirrors.AddToDeck(context, resultCard, isRandom: true);
        }
    }

    private static void OfferRelics(RunContext context, Player player, int count)
    {
        List<Reward> rewards = [];
        for (var i = 0; i < count; i++)
        {
            var rarity = RelicFactory.RollRarity(player.PlayerRng.Shops);
            var relic = RelicFactoryMirrors.PullNextRelicFromBack(context, player, rarity, static _ => true);
            rewards.Add(RelicRewardMirrors.Create(relic.ToMutable(), player));
        }

        RewardPagePreview.OfferAndObtainRelics(context, player, rewards);
    }
}
