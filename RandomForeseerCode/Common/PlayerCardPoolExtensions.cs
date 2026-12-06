using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;

namespace RandomForeseer.Common;

internal static class PlayerCardPoolExtensions
{
    public static IEnumerable<CardModel> GetUnlockedCards(this Player player, CardPoolModel cardPool)
    {
        return cardPool.GetUnlockedCards(player.UnlockState, player.RunState.CardMultiplayerConstraint);
    }

    public static IEnumerable<CardModel> GetUnlockedCharacterCards(this Player player)
    {
        return player.GetUnlockedCards(player.Character.CardPool);
    }

    public static IEnumerable<CardModel> GetUnlockedColorlessCards(this Player player)
    {
        return player.GetUnlockedCards(ModelDb.CardPool<ColorlessCardPool>());
    }

    public static IEnumerable<CardModel> GetUnlockedCurseCards(this Player player)
    {
        return player.GetUnlockedCards(ModelDb.CardPool<CurseCardPool>());
    }
}
