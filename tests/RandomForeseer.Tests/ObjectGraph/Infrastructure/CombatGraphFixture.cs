using MegaCrit.Sts2.Core.Combat;

namespace RandomForeseer.Tests.ObjectGraph.Infrastructure;

internal static class CombatGraphFixture
{
    // The first player-turn checksum reads every combat pile before normal play begins.
    public static void InitializePlayPhaseCardCosts(CombatState combat)
    {
        foreach (var player in combat.Players)
        {
            foreach (var card in player.PlayerCombatState!.AllCards)
            {
                _ = card.EnergyCost;
            }
        }
    }
}
