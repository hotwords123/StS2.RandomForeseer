using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="CardReward"/> generation and rerolls.</summary>
internal static class CardRewardMirrors
{
    /// <summary>Mirrors <see cref="CardReward(CardCreationOptions, int, Player, PlayerChoiceSynchronizer, CardSelectorStack)"/>.</summary>
    /// <remarks>
    /// For generation only. Supply prediction-owned options and attach only prediction-local
    /// <see cref="CardReward.AfterGenerated"/> handlers.
    /// </remarks>
    public static CardReward Create(RunContext context, CardCreationOptions options, int cardCount, Player player)
    {
        var reward = CreateEmpty(context, player);
        OptionCount(reward) = cardCount;
        // WithFlags mutates the supplied options. Vanilla shares them across both rolls.
        Options(reward) = options.WithFlags(CardCreationFlags.IsCardReward);
        RerollOptions(reward) = reward.Options;

        return reward;
    }

    /// <summary>Mirrors <see cref="CardReward(IEnumerable{CardModel}, CardCreationSource, Player, CardCreationOptions, PlayerChoiceSynchronizer, CardSelectorStack)"/>.</summary>
    /// <remarks>Supply prediction-owned cards. The initial offer runs reward modifiers without drawing again.</remarks>
    public static CardReward Create(
        RunContext context,
        IEnumerable<CardModel> cardsToOffer,
        CardCreationSource source,
        Player player,
        CardCreationOptions rerollOptions)
    {
        var reward = CreateEmpty(context, player);
        Options(reward) = new CardCreationOptions([], source, CardRarityOddsType.Uniform)
            .WithFlags(CardCreationFlags.NoCardPoolModifications |
                CardCreationFlags.NoCardModelModifications |
                CardCreationFlags.IsCardReward);
        RerollOptions(reward) = rerollOptions;
        CardsWereManuallySet(reward) = true;
        reward._cards.AddRange(cardsToOffer.Select(card => new CardCreationResult(card)));
        OptionCount(reward) = reward._cards.Count;

        return reward;
    }

    private static CardReward CreateEmpty(RunContext context, Player player)
    {
        context.RequirePredictionPlayer(player);

        // Both constructors capture live selection services. Generated rewards also subscribe to RelicObtained.
        var reward = (CardReward)RuntimeHelpers.GetUninitializedObject(typeof(CardReward));
        RewardPlayer(reward) = player;
        Cards(reward) = [];
        CanSkip(reward) = true;

        return reward;
    }

    /// <summary>Mirrors <see cref="CardReward.Reroll"/> on an existing offer.</summary>
    public static void Reroll(RunContext context, CardReward reward)
    {
        context.RequirePredictionPlayer(reward.Player);

        // Omit the declined-card statistics. Even a preset offer now draws from RerollOptions.
        reward.CanReroll = false;
        reward._hasBeenRerolled = true;
        reward._cards.Clear();
        Populate(reward, context);
    }

    /// <summary>Mirrors <see cref="CardReward.Populate"/>.</summary>
    public static void Populate(CardReward reward, RunContext context)
    {
        var player = reward.Player;
        var options = reward._hasBeenRerolled ? reward.RerollOptions : reward.Options;
        if (reward._cardsWereManuallySet && !reward._hasBeenRerolled)
        {
            if (CardRewardHookMirrors.TryModifyCardRewardOptions(
                    context,
                    player,
                    reward._cards,
                    options,
                    out var modifiers))
            {
                CardRewardHookMirrors.AfterModifyingCardRewardOptions(context, modifiers);
            }
        }
        else if (!reward.IsPopulated)
        {
            var cards = CardFactoryMirrors.CreateForReward(context, player, reward.OptionCount, options);
            reward._cards.AddRange(cards);

            // Skip selection alternatives. Generation callbacks see the populated cards.
            AfterGenerated(reward)?.Invoke();
        }
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<Player>k__BackingField")]
    private static extern ref Player RewardPlayer(Reward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(CardReward._cards))]
    private static extern ref List<CardCreationResult> Cards(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(CardReward._cardsWereManuallySet))]
    private static extern ref bool CardsWereManuallySet(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<CanSkip>k__BackingField")]
    private static extern ref bool CanSkip(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<OptionCount>k__BackingField")]
    private static extern ref int OptionCount(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<Options>k__BackingField")]
    private static extern ref CardCreationOptions Options(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<RerollOptions>k__BackingField")]
    private static extern ref CardCreationOptions RerollOptions(CardReward reward);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = nameof(CardReward.AfterGenerated))]
    private static extern ref Action? AfterGenerated(CardReward reward);
}
