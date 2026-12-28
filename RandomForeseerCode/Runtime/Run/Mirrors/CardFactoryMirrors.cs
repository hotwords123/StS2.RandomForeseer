using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="CardFactory"/> outside combat.</summary>
internal static class CardFactoryMirrors
{
    /// <summary>
    /// Mirrors <see cref="CardFactory.CreateForMerchant(Player, IEnumerable{CardModel}, IEnumerable{CardModel}, CardType)"/>.
    /// </summary>
    public static CardCreationResult CreateForMerchant(
        RunContext context,
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardType type)
    {
        var available = GetMerchantOptions(context, player, options, blacklist);
        var rarity = player.PlayerOdds.CardRarity.RollWithoutChangingFutureOdds(
            CardRarityOddsType.Shop,
            player.PlayerRng.Shops);
        rarity = MerchantHookMirrors.ModifyMerchantCardRarity(context, player, rarity);
        rarity = CardFactory.GetNextAllowedRarity(
            rarity,
            candidate => available.Any(card => card.Rarity == candidate && card.Type == type));
        if (rarity == CardRarity.None)
        {
            throw new InvalidOperationException($"No valid merchant card rarity for {type}.");
        }

        var candidates = available.Where(card => card.Rarity == rarity && card.Type == type);
        return CreateMerchantCard(context, player, candidates);
    }

    /// <summary>
    /// Mirrors <see cref="CardFactory.CreateForMerchant(Player, IEnumerable{CardModel}, IEnumerable{CardModel}, CardRarity)"/>.
    /// </summary>
    public static CardCreationResult CreateForMerchant(
        RunContext context,
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist,
        CardRarity rarity)
    {
        var available = GetMerchantOptions(context, player, options, blacklist);
        rarity = MerchantHookMirrors.ModifyMerchantCardRarity(context, player, rarity);
        return CreateMerchantCard(context, player, available.Where(card => card.Rarity == rarity));
    }

    private static CardModel[] GetMerchantOptions(
        RunContext context,
        Player player,
        IEnumerable<CardModel> options,
        IEnumerable<CardModel> blacklist)
    {
        options = MerchantHookMirrors.ModifyMerchantCardPool(context, player, options);
        options = options.Where(card => card.Rarity != CardRarity.Basic);
        return [.. CardFactory.FilterForRun(context.RunState, options).Except(blacklist)];
    }

    private static CardCreationResult CreateMerchantCard(
        RunContext context,
        Player player,
        IEnumerable<CardModel> candidates)
    {
        var rng = player.PlayerRng.Shops;
        var canonical = rng.NextItem(candidates)
                        ?? throw new InvalidOperationException("No valid merchant card.");
        var card = RunStateMirrors.CreateCard(context, canonical, player);

        // Even a negative upgrade chance consumes a Shops roll before the price roll.
        RollForUpgrade(context, player, card, -Really.bigNumber, rng);
        return new CardCreationResult(card);
    }

    /// <summary>
    /// Mirrors <see cref="CardFactory.CreateRandomCardForTransform(CardModel, bool, Rng)"/> and
    /// <see cref="CardFactory.CreateRandomCardForTransform(CardModel, IEnumerable{CardModel}, bool, Rng)"/>.
    /// </summary>
    /// <remarks>Supply the prediction's transformation RNG and, if specified, unfiltered candidates.</remarks>
    public static CardModel CreateRandomCardForTransform(
        RunContext context,
        CardModel original,
        Rng rng,
        IEnumerable<CardModel>? options = null)
    {
        context.RequirePredictionCard(original);
        var candidates = options == null
            ? CardFactory.GetDefaultTransformationOptions(original, isInCombat: false)
            : CardFactory.GetFilteredTransformationOptions(original, options, isInCombat: false);
        return RunStateMirrors.CreateCard(context, rng.NextItem(candidates)!, original.Owner);
    }

    /// <summary>Mirrors <see cref="CardFactory.CreateForReward(Player, int, CardCreationOptions)"/>.</summary>
    /// <remarks>
    /// Supply the prediction player and prediction-owned options. Only callers mirroring a CardReward
    /// constructor should add IsCardReward. Creation hooks can mutate the options in place.
    /// Vanilla rarity and upgrade odds read ascension from the active run, which must match the copy.
    /// Only generate rewards outside combat. Vanilla reward hooks can check the live CombatManager.IsEnding.
    /// </remarks>
    public static List<CardCreationResult> CreateForReward(
        RunContext context,
        Player player,
        int cardCount,
        CardCreationOptions options)
    {
        List<CardModel> blacklist = [];
        List<CardCreationResult> results = [];
        for (var i = 0; i < cardCount; i++)
        {
            var card = CreateForReward(context, player, blacklist, options);
            blacklist.Add(card.CanonicalInstance);
            results.Add(new CardCreationResult(card));

            // A replacement returned by a creation hook only applies to that draw.
            if (!options.Flags.HasFlag(CardCreationFlags.NoUpgradeRoll))
            {
                RollForUpgrade(context, player, card, 0m, options.RngOverride ?? player.PlayerRng.Rewards);
            }
        }

        if (!options.Flags.HasFlag(CardCreationFlags.NoModifyHooks) &&
            CardRewardHookMirrors.TryModifyCardRewardOptions(context, player, results, options, out var modifiers))
        {
            CardRewardHookMirrors.AfterModifyingCardRewardOptions(context, modifiers);
        }

        return results;
    }

    /// <summary>Mirrors <see cref="CardFactory.CreateForReward(Player, IEnumerable{CardModel}, CardCreationOptions)"/>.</summary>
    private static CardModel CreateForReward(
        RunContext context,
        Player player,
        IEnumerable<CardModel> blacklist,
        CardCreationOptions options)
    {
        options = CardRewardHookMirrors.ModifyCardRewardCreationOptions(context, player, options);
        var pool = options.GetPossibleCards(player).Except(blacklist).ToList();
        var available = CardFactory.FilterForRun(context.RunState, pool).ToArray();
        IEnumerable<CardModel> candidates;
        if (options.RarityOdds == CardRarityOddsType.Uniform)
        {
            candidates = available.Where(card => card.Rarity is not CardRarity.Basic and not CardRarity.Ancient);
        }
        else
        {
            var rarities = available.Select(card => card.Rarity).ToHashSet();
            var rarity = CardFactory.RollForRarity(player, options, rarities);
            if (rarity == CardRarity.None)
            {
                throw new InvalidOperationException($"No valid reward rarity for {options.RarityOdds}.");
            }

            candidates = available.Where(card => card.Rarity == rarity);
        }

        var rng = options.RngOverride ?? player.PlayerRng.Rewards;
        var canonical = rng.NextItem(candidates)
                        ?? throw new InvalidOperationException($"No valid reward card for {options.RarityOdds}.");
        return RunStateMirrors.CreateCard(context, canonical, player);
    }

    /// <summary>Mirrors <see cref="CardFactory.RollForUpgrade(Player, CardModel, decimal, Rng)"/>.</summary>
    private static void RollForUpgrade(
        RunContext context,
        Player player,
        CardModel card,
        decimal baseChance,
        Rng rng)
    {
        var roll = (decimal)rng.NextFloat();
        if (!card.IsUpgradable)
        {
            return;
        }

        if (card.Rarity != CardRarity.Rare)
        {
            baseChance += player.RunState.CurrentActIndex * CardFactory.UpgradedCardOddScaling;
        }

        var odds = CardRewardHookMirrors.ModifyCardRewardUpgradeOdds(context, player, card, baseChance);
        if (roll <= odds)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }
}
