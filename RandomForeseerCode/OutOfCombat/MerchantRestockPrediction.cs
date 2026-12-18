using System.Diagnostics.CodeAnalysis;
using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Mirrors;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat;

internal static class MerchantRestockPrediction
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(MerchantEntry entry)
    {
        // Check the displayed offer first so shops without a restock effect skip the run copy.
        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.MerchantRestockPredictionEnabled ||
            !MerchantPredictionUtils.TryGetCurrentInventory(entry, out var inventory) ||
            entry is not { IsStocked: true, EnoughGold: true } ||
            !HookMirrors.ShouldRefillMerchantEntry(entry.Player.RunState, entry, entry.Player))
        {
            return [];
        }

        if (TryPredictWithRuntime(entry, inventory, out var tips))
        {
            return tips;
        }

        var context = new RunPredictionContext(entry.Player);
        return entry switch
        {
            MerchantCardEntry cardEntry => PredictCard(context, cardEntry, inventory),
            MerchantPotionEntry potionEntry => PredictPotion(context, potionEntry, inventory),
            MerchantRelicEntry relicEntry => PredictRelic(context, relicEntry, inventory),
            _ => []
        };
    }

    private static bool TryPredictWithRuntime(
        MerchantEntry entry,
        MerchantInventory inventory,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        tips = null;
        if (entry is not MerchantPotionEntry potionEntry)
        {
            return false;
        }

        try
        {
            using var context = new RunContext(entry.Player.RunState);
            context.CopyMerchantInventory(inventory);

            tips = PredictPotionWithRuntime(context, potionEntry);
            return true;
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Runtime potion restock prediction failed. Falling back to original: {ex}");
            ModTelemetry.CaptureException(ex, "merchant_restock", "predict_potion_with_runtime");
            return false;
        }
    }

    private static IReadOnlyList<IHoverTip> PredictCard(
        RunPredictionContext context,
        MerchantCardEntry entry,
        MerchantInventory inventory)
    {
        var player = context.Player;
        var blacklist = inventory.CardEntries
            .Select(other => other.CreationResult?.Card.CanonicalInstance)
            .OfType<CardModel>()
            .ToHashSet();

        var options = HookMirrors.ModifyMerchantCardPool(player.RunState, player, entry._cardPool);
        options = options.Where(card => card.Rarity != CardRarity.Basic);
        options = CardFactory.FilterForRun(player.RunState, options);
        options = options.Except(blacklist);

        var filteredOptions = options.ToArray();

        IEnumerable<CardModel> candidates;
        if (entry._cardType is { } cardType)
        {
            var cardRarity = context.CardRarityOdds.RollWithoutChangingFutureOdds(CardRarityOddsType.Shop, context.Rng.Shops);
            cardRarity = HookMirrors.ModifyMerchantCardRarity(player.RunState, player, cardRarity);
            cardRarity = CardFactory.GetNextAllowedRarity(
                cardRarity,
                rarity => filteredOptions.Any(card => card.Rarity == rarity && card.Type == cardType));
            if (cardRarity == CardRarity.None)
            {
                throw new InvalidOperationException(
                    $"Could not predict a merchant card rarity for type {cardType}.");
            }

            candidates = filteredOptions.Where(card => card.Rarity == cardRarity && card.Type == cardType);
        }
        else if (entry._cardRarity is { } cardRarity)
        {
            cardRarity = HookMirrors.ModifyMerchantCardRarity(player.RunState, player, cardRarity);
            candidates = filteredOptions.Where(card => card.Rarity == cardRarity);
        }
        else
        {
            throw new InvalidOperationException("Merchant card entry has neither a card type nor a card rarity.");
        }

        var canonicalCard = context.Rng.Shops.NextItem(candidates)
            ?? throw new InvalidOperationException("Could not predict a merchant restock card.");
        var result = new CardCreationResult(CardPreviewUtils.CreateCard(canonicalCard, player));

        // CardFactory.CreateForMerchant consumes this Shops roll even with a negative base upgrade chance.
        CardRewardPrediction.RollForUpgrade(player, result.Card, -Really.bigNumber, context.Rng.Shops);
        HookMirrors.ModifyMerchantCardCreationResults(context, [result]);

        var cost = MerchantCardEntry.GetCost(result.Card);
        cost = Mathf.RoundToInt(cost * context.Rng.Shops.NextFloat(0.95f, 1.05f));
        cost = (int)HookMirrors.ModifyMerchantPrice(context.RunState, player, entry, cost);

        return
        [
            CreateTextTip(result.Card.Title, cost),
            PredictionHoverTipFactory.Card(result.Card)
        ];
    }

    // Keep the fallback independent of Runtime's inventory copy and mutable slot updates.
    private static IReadOnlyList<IHoverTip> PredictPotion(
        RunPredictionContext context,
        MerchantPotionEntry entry,
        MerchantInventory inventory)
    {
        _ = inventory;
        if (!CanProcurePotion(entry))
        {
            return [];
        }

        // Mirrors MerchantPotionEntry.RestockAfterPurchase. Vanilla computes a current-inventory blacklist but
        // accidentally passes an empty blacklist to FillSlot, so duplicate potions remain possible.
        var potion = PotionFactoryMirrors.CreateRandomPotionOutOfCombat(context.Player, context.Rng.Shops, []);

        var cost = MerchantPotionEntry.GetCost(potion.Rarity);
        cost = (int)Mathf.Round(cost * context.Rng.Shops.NextFloat(0.95f, 1.05f));
        cost = (int)HookMirrors.ModifyMerchantPrice(context.RunState, context.Player, entry, cost);
        return CreatePotionTips(potion, cost);
    }

    private static IReadOnlyList<IHoverTip> PredictPotionWithRuntime(RunContext context, MerchantPotionEntry source)
    {
        var entry = context.GetClone(source);
        if (!CanProcurePotion(entry))
        {
            return [];
        }

        var potion = MerchantPotionEntryMirrors.RestockAfterPurchase(entry);
        var cost = (int)HookMirrors.ModifyMerchantPrice(context.RunState, entry.Player, entry, entry._cost);
        return CreatePotionTips(potion, cost);
    }

    private static bool CanProcurePotion(MerchantPotionEntry entry)
    {
        // The player can free a slot after reading the preview, but cannot bypass a listener veto by doing so.
        return HookMirrors.ShouldProcurePotion(entry.Model!, entry.Player);
    }

    private static IReadOnlyList<IHoverTip> CreatePotionTips(PotionModel potion, int cost)
    {
        return
        [
            CreateTextTip(potion.Title.GetFormattedText(), cost),
            PredictionHoverTipFactory.Potion(potion)
        ];
    }

    private static IReadOnlyList<IHoverTip> PredictRelic(
        RunPredictionContext context,
        MerchantRelicEntry entry,
        MerchantInventory inventory)
    {
        var player = context.Player;
        var obtainedRelic = (RelicModel)entry.Model!.MutableClone();
        obtainedRelic.Owner = player;
        RelicPickupPrediction.FastForwardRelicPickup(context, obtainedRelic);

        var rarity = RelicFactory.RollRarity(context.Rng.Shops);
        var blacklist = inventory.RelicEntries
            .Select(other => other.Model?.CanonicalInstance)
            .OfType<RelicModel>()
            .ToHashSet();

        var relic = context.RelicGrabBag.PullFromBack(
            rarity,
            relic => !blacklist.Contains(relic) && relic.IsAllowedInShops,
            context.RunState) ?? RelicFactory.FallbackRelic;

        var cost = (int)Math.Round(relic.MerchantCost * context.Rng.Shops.NextFloat(0.85f, 1.15f));
        cost = (int)HookMirrors.ModifyMerchantPrice(context.RunState, player, entry, cost);
        cost = (int)obtainedRelic.ModifyMerchantPrice(player, entry, cost);

        return
        [
            CreateTextTip(relic.Title.GetFormattedText(), cost),
            PredictionHoverTipFactory.Relic(relic)
        ];
    }

    private static IHoverTip CreateTextTip(string modelName, int cost)
    {
        return PredictionHoverTipFactory.Text("merchant_restock", description =>
        {
            description.Add("Model", modelName);
            description.Add("Cost", cost);
        });
    }
}
