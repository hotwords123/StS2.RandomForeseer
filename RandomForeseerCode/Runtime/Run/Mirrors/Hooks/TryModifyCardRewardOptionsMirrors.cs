using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors <see cref="AbstractModel.TryModifyCardRewardOptions"/>.</summary>
internal static class TryModifyCardRewardOptionsMirrors
{
    public static bool HandleLastingCandy(
        LastingCandy relic,
        RunContext context,
        Player player,
        List<CardCreationResult> cardRewardOptions,
        CardCreationOptions creationOptions)
    {
        if (relic.Owner != player ||
            creationOptions.Source != CardCreationSource.Encounter ||
            !relic.IsInTriggeringCombat ||
            !creationOptions.Flags.HasFlag(CardCreationFlags.IsCardReward | CardCreationFlags.IsFromCombat))
        {
            return false;
        }

        var candidates = creationOptions.GetPossibleCards(player).ToList();
        var allowDupes = !candidates.Any(card => LastingCandy.CardPoolFilter(card, cardRewardOptions, false));
        bool Allowed(CardModel card) => LastingCandy.CardPoolFilter(card, cardRewardOptions, allowDupes);
        if (allowDupes && !candidates.Any(Allowed))
        {
            return false;
        }

        // The extra draw uses Rewards even when the parent used an override. NoModifyHooks ends recursion.
        var options = new CardCreationOptions(
                creationOptions.CardPools,
                CardCreationSource.Other,
                creationOptions.RarityOdds,
                card => (creationOptions.CardPoolFilter?.Invoke(card) ?? true) && Allowed(card))
            .WithFlags(CardCreationFlags.NoModifyHooks | CardCreationFlags.NoCardPoolModifications);
        var card = CardFactoryMirrors.CreateForReward(context, player, 1, options).FirstOrDefault()?.Card;
        if (card == null)
        {
            return false;
        }

        var result = new CardCreationResult(card);
        result.ModifyCard(card, relic);
        cardRewardOptions.Add(result);
        return true;
    }
}
