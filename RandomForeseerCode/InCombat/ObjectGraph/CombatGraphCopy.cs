using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.InCombat.ObjectGraph;

internal static class CombatGraphCopy
{
    /// <summary>Estimates the initial identity map capacity for one full combat graph.</summary>
    public static int EstimateCapacity(CombatState combatState)
    {
        var players = combatState.RunState.Players;
        var cards = combatState._allCards.Count;
        if (combatState.RunState is RunState runState)
        {
            cards += runState._allCards.Count;
        }

        // Counts are weighted by the identity map entries observed in representative combat graphs.
        var estimate = 80 + 50 * players.Count + 4 * cards + 30 * combatState.Enemies.Count;
        foreach (var player in players)
        {
            estimate += 3 * player.Relics.Count;
            estimate += player.PotionSlots.Count;
            estimate += player.PlayerCombatState?.OrbQueue.Orbs.Count ?? 0;
        }

        foreach (var ally in combatState._allies)
        {
            estimate += 3 * ally.Powers.Count;
        }

        foreach (var enemy in combatState._enemies)
        {
            estimate += 3 * enemy.Powers.Count;
        }

        return estimate + estimate / 10;
    }
}
