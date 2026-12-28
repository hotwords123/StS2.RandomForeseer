using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.ObjectGraph;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardPileCmdMirrors
{
    /// <summary>Mirrors <see cref="CardPileCmd.RemoveFromDeck(CardModel, bool)"/>.</summary>
    public static void RemoveFromDeck(RunContext context, CardModel card)
    {
        CardPileMirrors.RemoveInternal(context, card.Owner.Deck, card);
        card.HasBeenRemovedFromState = true;
    }

    /// <summary>Mirrors <see cref="CardPileCmd.AddCurseToDeck{T}"/>.</summary>
    public static CardModel AddCurseToDeck<T>(RunContext context, Player owner) where T : CardModel
    {
        var curse = ModelDb.Card<T>();
        if (curse.Type != CardType.Curse)
        {
            throw new ArgumentException($"{curse.Id} is not a curse.");
        }

        return AddToDeck(context, RunStateMirrors.CreateCard(context, curse, owner)).cardAdded;
    }

    /// <summary>Mirrors <see cref="CardPileCmd.Add(CardModel, PileType, CardPilePosition, AbstractModel, bool)"/>.</summary>
    /// <remarks>Only new cards entering the bottom of the deck. Set isRandom for the original random draw only.</remarks>
    public static CardPileAddResult AddToDeck(
        RunContext context,
        CardModel card,
        AbstractModel? clonedBy = null,
        bool isRandom = false)
    {
        context.RequirePredictionCard(card);
        var player = card.Owner;
        var result = new CardPileAddResult { cardAdded = card, targetPile = PileType.Deck };
        if (card.HasBeenRemovedFromState || player.Creature.IsDead)
        {
            return result;
        }

        if (!context.RunState.ContainsCard(card) || card.Pile != null || card.UpgradePreviewType.IsPreview())
        {
            throw context.Unsupported($"Expected a new run card when adding {card.Id} to the deck.");
        }

        // No vanilla listener implements AfterAddToDeckPrevented.
        if (!context.IterateHookListeners().All(listener => listener.ShouldAddToDeck(card)))
        {
            return result;
        }

        card.FloorAddedToDeck = context.RunState.TotalFloor;
        var added = ModifyCardBeingAddedToDeckMirrors.Invoke(context, card, out var modifiers);
        CardPileMirrors.AddInternal(context, player.Deck, added);

        result.success = true;
        result.cardAdded = added;
        result.modifyingModels = modifiers.Count > 0 ? modifiers : null;

        var kind = clonedBy != null
            ? DeckCardAdditionKind.Copy
            : isRandom
                ? DeckCardAdditionKind.Random
                : DeckCardAdditionKind.Fixed;
        var isModified = result.modifyingModels != null;
        context.Record(new DeckCardAdded(ModelSnapshotCopier.Copy(added), kind, isModified));
        AfterCardChangedPilesMirrors.Invoke(context, added, PileType.None, clonedBy);
        return result;
    }
}
