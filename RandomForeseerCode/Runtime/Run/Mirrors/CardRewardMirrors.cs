using HarmonyLib;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="CardReward"/> for custom reward pages.</summary>
internal static class CardRewardMirrors
{
    private static readonly AccessTools.FieldRef<CardReward, Action?> AfterGenerated =
        AccessTools.FieldRefAccess<CardReward, Action?>(nameof(CardReward.AfterGenerated));

    /// <summary>See <see cref="CardReward(CardCreationOptions, int, Player, PlayerChoiceSynchronizer, CardSelectorStack)"/>.</summary>
    /// <remarks>Supply prediction-owned options. Only attach prediction-local AfterGenerated handlers.</remarks>
    public static CardReward Create(RunContext context, CardCreationOptions options, int cardCount, Player player)
    {
        if (player.RunState != context.RunState)
        {
            throw context.Unsupported("Card rewards require a prediction player.");
        }

        var reward = new CardReward(options, cardCount, player);
        // Taking relics is outside generation. The native listener would bypass mirror dispatch.
        player.RelicObtained -= reward.OnRelicObtained;
        // A patched constructor may attach live handlers. Only run callbacks added by the prediction.
        AfterGenerated(reward) = null;
        return reward;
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

            // Skip selection alternatives. Generation callbacks run before the page-wide hooks.
            AfterGenerated(reward)?.Invoke();
        }
    }
}
