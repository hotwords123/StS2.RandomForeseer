using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Orbs;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    private const int MaxSimulatedChanneledOrbs = 1000;

    /// <summary>Mirrors <see cref="OrbCmd.AddSlots(Player, int)"/>.</summary>
    public void OrbAddSlots(Player player, int amount)
    {
        if (IsOverOrEnding)
        {
            return;
        }

        var orbQueue = State.GetPlayerCombatState(player).OrbQueue;
        orbQueue.AddCapacity(Math.Min(10 - orbQueue.Capacity, amount));
    }

    /// <summary>Mirrors <see cref="OrbCmd.RemoveSlots(Player, int)"/>.</summary>
    public void OrbRemoveSlots(Player player, int amount)
    {
        if (IsOverOrEnding)
        {
            return;
        }

        State.GetPlayerCombatState(player).OrbQueue.RemoveCapacity(amount);
    }

    /// <summary>Mirrors <see cref="OrbModel.TriggerPassive"/>.</summary>
    /// <remarks>Callers own the combat-end check. Turn-end triggers use this lower-level entry directly.</remarks>
    internal void TriggerOrbPassive(OrbModel orb, Creature? target)
    {
        var triggerCount = HookMirrors.ModifyOrbPassiveTriggerCount(this, orb, 1, out _);
        // Vanilla calls Hook.AfterModifyingOrbPassiveTriggerCount here, but all listeners are cosmetic.

        for (var i = 0; i < triggerCount; i++)
        {
            OrbMirrors.InvokePassive(this, orb, target);
        }
    }

    /// <summary>See <see cref="OrbModel.GetRandomOrb"/>. Hidden channels leave the queue unchanged.</summary>
    public void OrbChannelRandom(Player player)
    {
        if (OmitRandomOrbChannels)
        {
            if (!IsOverOrEnding)
            {
                History.RecordRisk(PredictionRiskReason.RandomOrbChannelOmitted);
            }

            return;
        }

        RandomOrbContext? randomContext = null;
        OrbModel? orb = null;
        if (_decisionProviders != null && GetCurrentSource() is { } source)
        {
            var candidates = Array.ConvertAll(OrbModel._validOrbs, ModelDb.GetById<OrbModel>);
            randomContext = new RandomOrbContext(source, candidates);
            var decision = _decisionProviders.Invoke(
                randomContext,
                static (provider, context) => provider.PickOrb(context));

            switch (decision.Kind)
            {
                case DecisionKind.Handled:
                    orb = decision.Value;
                    break;

                case DecisionKind.Unsupported:
                    History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                    return;
            }
        }

        orb ??= OrbModel.GetRandomOrb(Rng.CombatOrbGeneration);
        OrbChannel(player, orb.ToMutable(), randomContext);
    }

    // Mirrors OrbCmd.Channel<T> without mutating the real orb queue.
    public void OrbChannel<T>(Player player, int count = 1) where T : OrbModel
    {
        for (var i = 0; i < count; i++)
        {
            if (!OrbChannel(player, ModelDb.Orb<T>().ToMutable()))
            {
                break;
            }
        }
    }

    public bool OrbChannel(Player player, OrbModel orb) => OrbChannel(player, orb, null);

    // Mirrors OrbCmd.Channel without VFX/SFX, waits, real queue mutation, or async hook execution.
    private bool OrbChannel(Player player, OrbModel orb, RandomOrbContext? randomContext)
    {
        if (IsOverOrEnding)
        {
            return false;
        }

        if (History.Count<CombatPredictionOrbChanneledEntry>() >= MaxSimulatedChanneledOrbs)
        {
            History.RecordRisk(PredictionRiskReason.OrbChannelLimitExceeded);
            return false;
        }

        var orbQueue = State.GetPlayerCombatState(player).OrbQueue;
        if (player.Character.BaseOrbSlotCount == 0 && orbQueue.Capacity == 0)
        {
            OrbAddSlots(player, 1);
        }

        orb.AssertMutable();
        orb.Owner = player;

        if (orbQueue.Capacity > 0 && orbQueue.Orbs.Count >= orbQueue.Capacity)
        {
            OrbEvokeNext(player);

            // Vanilla OrbCmd.Channel immediately calls OrbQueue.TryEnqueue after EvokeNext. If
            // evoke side effects synchronously channel another orb and refill the freed slot,
            // vanilla throws "OrbQueue is full" here. Prediction fails closed instead of
            // reproducing that bug or inventing additional evokes to make room.
            if (orbQueue.Orbs.Count >= orbQueue.Capacity)
            {
                History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                return false;
            }
        }

        if (!orbQueue.TryEnqueue(orb))
        {
            return false;
        }

        History.OrbChanneled(orb);

        // EvokeNext can complete a nested channel first. Notify in enqueue order,
        // including default draws, before a channel hook can request the next orb.
        if (randomContext != null && _decisionProviders != null)
        {
            var notified = _decisionProviders.Notify(
                randomContext,
                orb,
                static (provider, context, channeledOrb) => provider.OnRandomOrbChanneled(context, channeledOrb));
            if (!notified)
            {
                History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
            }
        }

        HookMirrors.AfterOrbChanneled(this, player, orb);
        return true;
    }

    // Mirrors OrbCmd.EvokeNext without mutating the real orb queue.
    public void OrbEvokeNext(Player player, int repeat = 1, bool dequeue = true)
    {
        var orbQueue = State.GetPlayerCombatState(player).OrbQueue;
        for (var i = 0; i < repeat && orbQueue.Orbs.Count > 0; i++)
        {
            OrbEvoke(player, orbQueue.Orbs[0], dequeue: dequeue && i == repeat - 1);
        }
    }

    // Mirrors OrbCmd.EvokeLast.
    public void OrbEvokeLast(Player player, bool dequeue = true)
    {
        var orbQueue = State.GetPlayerCombatState(player).OrbQueue;
        if (orbQueue.Orbs.Count > 0)
        {
            OrbEvoke(player, orbQueue.Orbs[^1], dequeue);
        }
    }

    // Mirrors OrbCmd.Evoke without VFX/SFX, choice-context model stack updates, or real queue mutation.
    public void OrbEvoke(Player player, OrbModel evokedOrb, bool dequeue = true)
    {
        if (IsOverOrEnding)
        {
            return;
        }

        var orbQueue = State.GetPlayerCombatState(player).OrbQueue;
        if (orbQueue.Orbs.Count <= 0)
        {
            return;
        }

        // Dequeue excludes the orb from new listener snapshots. Older snapshots check its removal
        // flag, which vanilla sets only after AfterOrbEvoked finishes.
        var removed = dequeue && orbQueue.Remove(evokedOrb);
        var targets = OrbMirrors.InvokeEvoke(this, evokedOrb);

        if (State.ContainsCreature(player.Creature))
        {
            HookMirrors.AfterOrbEvoked(this, evokedOrb, targets);
            if (removed)
            {
                evokedOrb.RemoveInternal();
            }
        }
    }

    /// <summary>Mirrors <see cref="OrbCmd.Passive"/> with countAffectedByHooks disabled.</summary>
    public void OrbPassive(OrbModel orb, Creature? target = null)
    {
        if (IsOverOrEnding)
        {
            return;
        }

        OrbMirrors.InvokePassive(this, orb, target);
    }
}
