using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.ObjectGraph;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="CardCmd"/> for out-of-combat card changes.</summary>
internal static class CardCmdMirrors
{
    /// <summary>Mirrors <see cref="CardCmd.Transform(IEnumerable{CardTransformation}, Rng, CardPreviewStyle)"/>.</summary>
    /// <remarks>Deck cards only. Supply a prediction-owned RNG for transformations without a preset replacement.</remarks>
    public static List<CardPileAddResult> Transform(
        RunContext context,
        IEnumerable<CardTransformation> transformations,
        Rng? rng)
    {
        // Materialize first: callers such as Pandora's Box roll all preset replacements before any removal.
        var batch = transformations.ToArray();
        List<(CardTransformation Change, CardPile Pile, int Index, CardModel Replacement)> pending = [];
        foreach (var change in batch)
        {
            var original = change.Original;
            context.RequirePredictionCard(original);
            if (original.Pile is not { Type: PileType.Deck } pile || !original.IsTransformable)
            {
                throw context.Unsupported($"Expected a transformable deck card, got {original.Id}.");
            }

            // The index reflects removals already made in this batch.
            var index = pile._cards.IndexOf(original);
            var replacement = change.Replacement ?? CardFactoryMirrors.CreateRandomCardForTransform(
                context,
                original,
                rng ?? throw new ArgumentNullException(nameof(rng)),
                change.ReplacementOptions);
            CardPileMirrors.RemoveInternal(context, pile, original);
            pending.Add((change, pile, index, replacement));
        }

        pending.Sort(CardCmd.PileIndexSort);
        List<CardPileAddResult> results = [];
        foreach (var (change, pile, _, replacement) in pending)
        {
            replacement.AssertMutable();
            if (replacement.Owner != change.Original.Owner)
            {
                throw context.Unsupported("A transformation must preserve the card owner.");
            }

            // Transform bypasses ShouldAddToDeck and appends the modified replacement to the deck.
            var added = ModifyCardBeingAddedToDeckMirrors.Invoke(context, replacement, out var modifiers);
            added.FloorAddedToDeck = context.RunState.TotalFloor;
            CardPileMirrors.AddInternal(context, pile, added);
            context.Record(new DeckCardTransformed(
                ModelSnapshotCopier.Copy(change.Original),
                ModelSnapshotCopier.Copy(added)));
            AfterCardChangedPilesMirrors.Invoke(context, added, pile.Type, null);
            // The only vanilla transformation callback removes Sovereign Blade's combat visual.
            results.Add(new CardPileAddResult { success = true, cardAdded = added, modifyingModels = modifiers });
        }

        // RemoveFromState would look up the pile again. The originals are already detached.
        foreach (var item in pending)
        {
            item.Change.Original.HasBeenRemovedFromState = true;
        }

        return results;
    }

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

    /// <summary>Mirrors <see cref="CardCmd.Downgrade"/>.</summary>
    public static void Downgrade(RunContext context, CardModel card)
    {
        context.RequirePredictionCard(card);

        var level = card.CurrentUpgradeLevel;
        card.DowngradeInternal();
        if (card.CurrentUpgradeLevel != level && card.Pile?.Type == PileType.Deck)
        {
            context.Record(new DeckCardDowngraded(ModelSnapshotCopier.Copy(card)));
        }
    }

    /// <summary>Mirrors <see cref="CardCmd.Enchant{T}(CardModel, decimal)"/>.</summary>
    public static T? Enchant<T>(RunContext context, CardModel card, decimal amount) where T : EnchantmentModel =>
        Enchant(context, ModelDb.Enchantment<T>().ToMutable(), card, amount) as T;

    /// <summary>Mirrors <see cref="CardCmd.Enchant(EnchantmentModel, CardModel, decimal)"/>.</summary>
    public static EnchantmentModel Enchant(
        RunContext context,
        EnchantmentModel enchantment,
        CardModel card,
        decimal amount)
    {
        context.RequirePredictionCard(card);
        enchantment.AssertMutable();

        var applied = CardPreviewUtils.EnchantCard(enchantment, card, amount)
            ?? throw new InvalidOperationException($"Cannot enchant {card.Id} with {enchantment.Id}.");

        if (card.Pile?.Type == PileType.Deck)
        {
            context.Record(new DeckCardEnchanted(ModelSnapshotCopier.Copy(card)));
        }

        return applied;
    }
}
