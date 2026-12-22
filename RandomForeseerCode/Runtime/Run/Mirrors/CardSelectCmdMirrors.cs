using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.Runtime.Run.Mirrors;

internal static class CardSelectCmdMirrors
{
    /// <summary>Mirrors <see cref="CardSelectCmd.FromDeckForTransformation"/> for a fixed number of picks.</summary>
    /// <remarks>
    /// Returns eligible cards in deck order. When <paramref name="requiresSelection"/> is true, the caller
    /// must resolve the choice before applying effects. Otherwise all returned cards are selected.
    /// </remarks>
    public static IReadOnlyList<CardModel> FromDeckForTransformation(
        RunContext context,
        Player player,
        int count,
        out bool requiresSelection)
    {
        context.RequirePredictionPlayer(player);
        var candidates = player.Deck.Cards
            .Where(card => card.Type != CardType.Quest && card.IsTransformable)
            .ToList();
        requiresSelection = candidates.Count > count;
        return candidates;
    }
}
