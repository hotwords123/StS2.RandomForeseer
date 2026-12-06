using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Runs;

namespace RandomForeseer.InCombat.Extensions;

internal static class CombatStateExtensions
{
    public static bool IsPlayerPlayPhase(this CombatState combatState) =>
        combatState.CurrentSide == CombatSide.Player &&
        RunManager.Instance.ActionQueueSynchronizer.CombatState == ActionSynchronizerCombatState.PlayPhase;
}
