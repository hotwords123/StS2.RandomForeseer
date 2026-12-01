using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    // Mirrors CreatureCmd.Heal's state mutation and HP-change hook without mutating real Creature state.
    // VFX/SFX, map-point history, waits, and player hook activation on revive are intentionally omitted.
    public void Heal(Creature creature, decimal amount)
    {
        if (IsEnding && !creature.IsPlayer)
        {
            return;
        }

        var creatureState = State.GetCreature(creature);
        creatureState.Heal(amount);

        if (amount > 0m)
        {
            HookMirrors.AfterCurrentHpChanged(this, creature, amount);
        }
    }

    /// <summary>Mirrors <see cref="CreatureCmd.LoseMaxHp"/>.</summary>
    public void LoseMaxHp(Creature creature, decimal amount, PredictedCard? cardSource)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var state = State.GetCreature(creature);
        var newMaxHp = state.MaxHp - amount;
        if (state.CurrentHp > newMaxHp)
        {
            Damage(
                [creature],
                state.CurrentHp - newMaxHp,
                cardSource is null ? DamageProps.nonCardHpLoss : DamageProps.cardHpLoss,
                cardSource?.Preview.Owner.Creature,
                cardSource,
                cardPlay: null);
        }

        var hpBeforeClamp = state.CurrentHp;
        state.SetMaxHp(Math.Max(1m, newMaxHp));
        if (state.CurrentHp < hpBeforeClamp)
        {
            History.HpClamped(creature, hpBeforeClamp - state.CurrentHp);
        }
    }

    /// <summary>Mirrors <see cref="CreatureCmd.Stun(Creature, string?)"/>.</summary>
    public void Stun(Creature creature)
    {
        if (creature.Monster == null)
        {
            Entry.Logger.Warn($"Attempted to stun a non-monster creature: {creature.LogName}");
            return;
        }

        if (!State.ContainsCreature(creature))
        {
            return;
        }

        State.GetCreature(creature).Stun();
    }
}
