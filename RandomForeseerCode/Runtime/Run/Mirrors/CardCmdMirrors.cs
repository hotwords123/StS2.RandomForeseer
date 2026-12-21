using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using RandomForeseer.Common;
using RandomForeseer.ObjectGraph;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="CardCmd"/> for out-of-combat card changes.</summary>
internal static class CardCmdMirrors
{
    /// <summary>Mirrors <see cref="CardCmd.Upgrade(CardModel, CardPreviewStyle)"/>.</summary>
    public static void Upgrade(RunContext context, CardModel card)
    {
        context.RequirePredictionCard(card);

        // Vanilla deck commands also write map history and can start card previews.
        var level = card.CurrentUpgradeLevel;
        CardPreviewUtils.UpgradeCard(card);
        if (card.CurrentUpgradeLevel != level && card.Pile?.Type == PileType.Deck)
        {
            context.Record(new DeckCardUpgraded(ModelSnapshotCopier.Copy(card)));
        }
    }

    /// <summary>Mirrors <see cref="CardCmd.Enchant{T}(CardModel, decimal)"/>.</summary>
    public static T? Enchant<T>(RunContext context, CardModel card, decimal amount) where T : EnchantmentModel
    {
        context.RequirePredictionCard(card);

        var enchantment = ModelDb.Enchantment<T>().ToMutable();
        var applied = CardPreviewUtils.EnchantCard(enchantment, card, amount)
            ?? throw new InvalidOperationException($"Cannot enchant {card.Id} with {enchantment.Id}.");

        if (card.Pile?.Type == PileType.Deck)
        {
            context.Record(new DeckCardEnchanted(ModelSnapshotCopier.Copy(card)));
        }

        return applied as T;
    }
}
