using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.Runtime.Run;

internal static class RandomCurses
{
    /// <summary>
    /// Draws without replacement as in <see cref="DistinguishedCape.AfterObtained"/>,
    /// <see cref="NeowsBones.AfterObtained"/> and <see cref="MuseumOfTorture.TakeRelic"/>.
    /// </summary>
    public static void AddToDeck(RunContext context, Player player, int count)
    {
        context.RequirePredictionPlayer(player);
        var curses = ModelDb.CardPool<CurseCardPool>()
            .GetUnlockedCards(player.UnlockState, context.RunState.CardMultiplayerConstraint)
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();

        for (var i = 0; i < count; i++)
        {
            var curse = player.PlayerRng.NonCombatGeneration.NextItem(curses)
                        ?? throw context.Unsupported("No eligible curse remains.");
            curses.Remove(curse);
            var card = RunStateMirrors.CreateCard(context, curse, player);
            CardPileCmdMirrors.AddToDeck(context, card, isRandom: true);
        }
    }
}
