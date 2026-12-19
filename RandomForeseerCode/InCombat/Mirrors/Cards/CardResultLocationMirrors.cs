using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Cards;

using Registry = MethodMirrorRegistry<CardModel, CardResultLocationMirrorContext, CardLocation>;

// Mirrors CardModel.GetResultLocationForCardPlay without calling virtual methods on detached
// preview cards. In particular, TheBall's original override would advance the real CombatTargets RNG.
internal static class CardResultLocationMirrors
{
    private static readonly MirrorMethodSpec GetResultLocationForCardPlay = new(
        typeof(CardModel),
        "GetResultLocationForCardPlay",
        ReflectionFlags.NonPublicInstance,
        []);

    private static readonly Registry Registry = CreateRegistry();

    public static CardLocation GetResultLocation(
        CombatPredictionSimulator simulator,
        PredictedCard card)
    {
        var preview = card.MutablePreview;
        var result = GetBaseResultLocation(simulator, card);

        return Registry.Invoke(preview, new()
        {
            Simulator = simulator,
            Card = card,
            BaseResult = result
        }, result).Value;
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(GetResultLocationForCardPlay);

        registry.Register<ParticleWall>(HandleParticleWall);
        registry.Register<ShiningStrike>(HandleShiningStrike);
        registry.Register<TheBall>(HandleTheBall);

        return registry;
    }

    private static CardLocation GetBaseResultLocation(
        CombatPredictionSimulator simulator,
        PredictedCard card)
    {
        var preview = card.MutablePreview;
        if (preview.IsDupe || preview.Type is CardType.Power)
        {
            return new(preview.Owner, PileType.None, CardPilePosition.Bottom);
        }

        if (preview.ExhaustOnNextPlay || card.GetKeywords(simulator).Contains(CardKeyword.Exhaust))
        {
            preview.ExhaustOnNextPlay = false;
            return new(preview.Owner, PileType.Exhaust, CardPilePosition.Bottom);
        }

        return new(preview.Owner, PileType.Discard, CardPilePosition.Bottom);
    }

    private static CardLocation HandleParticleWall(
        ParticleWall _,
        CardResultLocationMirrorContext context)
    {
        var result = context.BaseResult;
        if (result.pileType is PileType.Discard)
        {
            result.pileType = PileType.Hand;
        }
        return result;
    }

    private static CardLocation HandleShiningStrike(
        ShiningStrike _,
        CardResultLocationMirrorContext context)
    {
        var result = context.BaseResult;
        if (result.pileType is PileType.Discard)
        {
            result.pileType = PileType.Draw;
            result.position = CardPilePosition.Top;
        }
        return result;
    }

    private static CardLocation HandleTheBall(TheBall preview, CardResultLocationMirrorContext context)
    {
        var result = context.BaseResult;
        var owner = preview.Owner;
        var teammates = context.State.GetTeammatesOf(owner.Creature)
            .Where(creature =>
                context.State.GetCreature(creature).IsAlive &&
                creature.IsPlayer &&
                creature.Player != owner)
            .ToArray();

        // After a transfer, the card in the trace can still belong to the previous player.
        if (context.Simulator.SelectRandomTarget(teammates, preview)?.Player is not { } recipient)
        {
            return result;
        }

        result.player = recipient;
        if (result.pileType is PileType.Discard)
        {
            result.pileType = PileType.Draw;
            result.position = CardPilePosition.Random;
        }
        return result;
    }
}

internal sealed class CardResultLocationMirrorContext : CombatCardMirrorContext<CardModel>
{
    public required CardLocation BaseResult { get; init; }

    protected override AbstractModel GetDispatchSource(CardModel _) => OriginalCard;
}
