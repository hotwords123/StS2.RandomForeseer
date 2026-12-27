using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RunState"/> operations on the copied run.</summary>
internal static class RunStateMirrors
{
    /// <summary>Mirrors <see cref="RunState.CreateCard{T}(Player)"/>.</summary>
    public static T CreateCard<T>(RunContext context, Player owner) where T : CardModel =>
        (T)CreateCard(context, ModelDb.Card<T>(), owner);

    /// <summary>Mirrors <see cref="RunState.CreateCard(CardModel, Player)"/>.</summary>
    public static CardModel CreateCard(RunContext context, CardModel canonicalCard, Player owner)
    {
        context.RequirePredictionPlayer(owner);

        var card = canonicalCard.ToMutable();
        context.RunState.AddCard(card, owner);
        // CardModel.AfterCreated is not mirrored. Current predictions do not depend on it.
        return card;
    }

    /// <summary>Mirrors <see cref="RunState.CloneCard"/>.</summary>
    public static CardModel CloneCard(RunContext context, CardModel mutableCard)
    {
        context.RequirePredictionCard(mutableCard);
        return context.RunState.CloneCard(mutableCard);
    }
}
