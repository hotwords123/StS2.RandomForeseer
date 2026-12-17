using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>Mirrors <see cref="ArrowCmd.GainArrowSlot(Player)"/>.</summary>
    public void GainArrowSlot(Player player) =>
        State.GetPlayerCombatState(player).GainArrow();

    /// <summary>Mirrors <see cref="ArrowCmd.PlayerHasAnyArrows(Player)"/>.</summary>
    public bool PlayerHasAnyArrows(Player player) =>
        TryGetNextArrowToShoot(player) is not null;

    /// <summary>Mirrors <see cref="ArrowCmd.GetAvailableArrowCount(Player)"/>.</summary>
    public int GetAvailableArrowCount(Player player) =>
        State.GetPlayerCombatState(player).AvailableArrowCount;

    /// <summary>Mirrors <see cref="ArrowCmd.CreatureIsImpaledByArrow(Creature)"/>.</summary>
    public bool CreatureIsImpaledByArrow(Creature creature) =>
        State.HasPower<ImpaledPower>(creature);

    /// <summary>Mirrors <see cref="ArrowCmd.CreatureIsImpaledByPlayersArrow(Creature, Player)"/>.</summary>
    public bool CreatureIsImpaledByPlayersArrow(Creature creature, Player player) =>
        State.GetPowerInstances<ImpaledPower>(creature).Any(power => power.Applier == player.Creature);

    /// <summary>Mirrors <see cref="ArrowCmd.ShootArrowAtTarget(Creature, Player, PlayerChoiceContext, CardModel?, Func{Task}?)"/>.</summary>
    public bool ShootArrowAtTarget(
        Creature target,
        Player player,
        PredictedCard? card,
        Action? actionToPerform = null)
    {
        return ShootArrowAtTarget(target, player, card, actionToPerform, impaledSource: card);
    }

    /// <summary>Mirrors <see cref="ArrowCmd.ShootArrowAtTarget(Creature, Player, AttackCommand, PlayerChoiceContext)"/>.</summary>
    public bool ShootArrowAtTarget(Creature target, Player player, PredictedCard card, AttackCommand attackCommand)
    {
        // Both vanilla ShootArrowAtTarget overloads pass the source card to TryShootArrow, PowerCmd.Apply
        // and DislodgeArrow. For Hook.AfterArrowImpaled, the callback overload forwards the same card,
        // while the AttackCommand overload passes null even though attackCommand.CardPlay.Card is available.
        // We keep impaledSource separate so the shared implementation faithfully mirrors both overloads.
        return ShootArrowAtTarget(target, player, card, () => ExecuteAttack(attackCommand), impaledSource: null);
    }

    /// <summary>Mirrors <see cref="ArrowCmd.TryShootArrow(Player, PlayerChoiceContext, CardModel?)"/>.</summary>
    public SimArrowSlot? TryShootArrow(Player player, PredictedCard? source)
    {
        var arrow = TryGetNextArrowToShoot(player);
        if (arrow is not null)
        {
            arrow.Status = ArrowStatus.Away;
            History.ArrowShot(arrow);
        }

        HookMirrors.AfterArrowShot(this, player, arrow, source);
        return arrow;
    }

    /// <summary>Mirrors <see cref="ArrowCmd.ImpaleTarget(Creature, ArrowSlot, Func{Task}?, PlayerChoiceContext, CardModel?)"/>.</summary>
    public void ImpaleTarget(Creature target, SimArrowSlot arrowSlot, Action? actionToPerform, PredictedCard? card)
    {
        ImpaleTarget(target, arrowSlot, actionToPerform, card, impaledSource: card);
    }

    /// <summary>Mirrors <see cref="ArrowCmd.DislodgeArrow(Creature, Player, PlayerChoiceContext, CardModel?)"/>.</summary>
    public bool TryDislodgeArrow(Creature target, Player player, PredictedCard? source)
    {
        var power = State.GetPowerInstances<ImpaledPower>(target)
            .FirstOrDefault(p => p.Applier == player.Creature);
        if (power is null || !ImpaledPowerMirrors.HasArrows(power, this))
        {
            return false;
        }

        DislodgeArrow(power, source);
        ImpaledPowerMirrors.RemoveIfNoArrows(power, this);
        return true;
    }

    /// <summary>Mirrors <see cref="ArrowCmd.DislodgeArrow(MegaCrit.Sts2.Core.Combat.ICombatState, ImpaledPower, PlayerChoiceContext, CardModel?)"/>.</summary>
    public void DislodgeArrow(ImpaledPower impaledArrow, PredictedCard? source)
    {
        var arrow = ImpaledPowerMirrors.RemoveFirstArrow(impaledArrow, this);
        HookMirrors.AfterArrowDislodged(this, impaledArrow, arrow, source);
        RetrieveArrow(arrow);
    }

    /// <summary>Mirrors <see cref="ArrowCmd.RetrieveArrow"/>.</summary>
    private static void RetrieveArrow(SimArrowSlot arrowSlot)
    {
        arrowSlot.Status = ArrowStatus.Retrieved;
    }

    /// <summary>Mirrors <see cref="ArrowCmd.TryGetNextArrowToShoot"/>.</summary>
    private SimArrowSlot? TryGetNextArrowToShoot(Player player) =>
        State.GetPlayerCombatState(player).Arrows.LastOrDefault(slot => slot.IsAvailable);

    private bool ShootArrowAtTarget(
        Creature target,
        Player player,
        PredictedCard? card,
        Action? actionToPerform,
        PredictedCard? impaledSource)
    {
        if (State.GetCreature(target).IsDead || TryShootArrow(player, card) is not { } arrow)
        {
            return false;
        }

        ImpaleTarget(target, arrow, actionToPerform, card, impaledSource);
        return true;
    }

    /// <summary>See <see cref="ArrowCmd.ImpaleTarget(Creature, ArrowSlot, AttackCommand, PlayerChoiceContext)"/>.</summary>
    private void ImpaleTarget(
        Creature target,
        SimArrowSlot arrowSlot,
        Action? actionToPerform,
        PredictedCard? card,
        PredictedCard? impaledSource)
    {
        var targetState = State.GetCreature(target);
        if (targetState.IsDead)
        {
            RetrieveArrow(arrowSlot);
            return;
        }

        actionToPerform?.Invoke();

        var impaledInstance = State.GetPowerInstances<ImpaledPower>(target)
            .FirstOrDefault(power => power.Applier == arrowSlot.Owner.Creature);
        if (impaledInstance is null)
        {
            impaledInstance = (ImpaledPower)ModelDb.Power<ImpaledPower>().ToMutable();
            ApplyPower(impaledInstance, target, 1m, arrowSlot.Owner.Creature, card);
        }

        // Vanilla runs the hook even if the shot killed the target and Apply did not attach the power.
        ImpaledPowerMirrors.AddArrow(impaledInstance, this, arrowSlot);
        HookMirrors.AfterArrowImpaled(this, impaledInstance, arrowSlot, impaledSource);
        if (targetState.IsDead && ImpaledPowerMirrors.GetArrows(impaledInstance, this).Contains(arrowSlot))
        {
            DislodgeArrow(impaledInstance, card);
        }
    }
}
