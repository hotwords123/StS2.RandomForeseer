using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using Rider = MegaCrit.Sts2.Core.Models.Events.TinkerTime.RiderEffect;

namespace RandomForeseer.OutOfCombat.Events;

internal sealed record TinkerTimeOptions(CardType Type, params Rider[] Riders)
{
    // Preserve the order used by ChooseRiderEffect before TakeRandom shuffles each pool.
    public static readonly IReadOnlyDictionary<string, TinkerTimeOptions> ByKey =
        new Dictionary<string, TinkerTimeOptions>
        {
            ["TINKER_TIME.pages.CHOOSE_CARD_TYPE.options.ATTACK"] =
                new(CardType.Attack, Rider.Sapping, Rider.Violence, Rider.Choking),
            ["TINKER_TIME.pages.CHOOSE_CARD_TYPE.options.SKILL"] =
                new(CardType.Skill, Rider.Energized, Rider.Wisdom, Rider.Chaos),
            ["TINKER_TIME.pages.CHOOSE_CARD_TYPE.options.POWER"] =
                new(CardType.Power, Rider.Expertise, Rider.Curious, Rider.Improvement)
        };

    /// <summary>Draws the next page's two variants using the supplied prediction RNG.</summary>
    public IReadOnlyList<CardModel> CreatePreviews(Player player, Rng rng) =>
    [
        .. Riders.TakeRandom(2, rng).Select(rider =>
        {
            var card = (MadScience)CardPreviewUtils.CreateCard(ModelDb.Card<MadScience>(), player);
            card.TinkerTimeType = Type;
            card.TinkerTimeRider = rider;
            return card;
        })
    ];

    public static IHoverTip RemoveVanillaCard(Rider rider = Rider.None) =>
        PredictionHoverTipFactory.RemoveVanilla(tip =>
            tip is CardHoverTip { Card: MadScience card } && card.TinkerTimeRider == rider);
}
