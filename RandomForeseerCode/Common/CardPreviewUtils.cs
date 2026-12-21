using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Common;

internal static class CardPreviewUtils
{
    public static CardModel CreateCard(CardModel canonicalCard, Player player)
    {
        var card = canonicalCard.ToMutable();
        card.Owner = player;
        return card;
    }

    /// <summary>
    /// Mirrors <see cref="CardCmd.Upgrade(CardModel, MegaCrit.Sts2.Core.Nodes.CommonUi.CardPreviewStyle)"/>.
    /// Does nothing if the card is not upgradable.
    /// </summary>
    public static void UpgradeCard(CardModel card)
    {
        if (!card.IsUpgradable)
        {
            return;
        }

        card.UpgradeInternal();
        card.FinalizeUpgradeInternal();
    }

    /// <summary>
    /// Same as <see cref="UpgradeCard"/>, but returns a new upgraded card instead of modifying the original card.
    /// Returns the original card if it is not upgradable.
    /// </summary>
    public static CardModel CreateUpgradedCard(CardModel card)
    {
        if (!card.IsUpgradable)
        {
            return card;
        }

        var previewCard = (CardModel)card.MutableClone();
        UpgradeCard(previewCard);
        return previewCard;
    }

    /// <summary>
    /// Mirrors <see cref="CardCmd.Enchant(EnchantmentModel, CardModel, decimal)"/>.
    /// Returns the applied enchantment, or null if the card cannot be enchanted.
    /// </summary>
    public static EnchantmentModel? EnchantCard(EnchantmentModel enchantment, CardModel card, decimal amount)
    {
        if (!enchantment.CanEnchant(card))
        {
            return null;
        }

        if (card.Enchantment is null)
        {
            card.EnchantInternal(enchantment, amount);
            enchantment.ModifyCard();
        }
        else
        {
            // The CanEnchant check above ensures that the existing enchantment is the same type as the new enchantment.
            card.Enchantment.Amount += (int)amount;
        }

        card.FinalizeUpgradeInternal();
        return card.Enchantment;
    }

    /// <summary>
    /// Same as <see cref="EnchantCard"/>, but returns a new enchanted card instead of modifying the original card.
    /// Returns the original card if it cannot be enchanted by the given enchantment.
    /// </summary>
    /// <returns></returns>
    public static CardModel CreateEnchantedCard(EnchantmentModel enchantment, CardModel card, decimal amount)
    {
        if (!enchantment.CanEnchant(card))
        {
            return card;
        }

        var previewCard = (CardModel)card.MutableClone();
        EnchantCard(enchantment, previewCard, amount);
        return previewCard;
    }
}
