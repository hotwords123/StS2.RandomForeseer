using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>Mirrors <see cref="CreatureCmd.Heal"/>.</summary>
    public void Heal(Creature creature, decimal amount)
    {
        if (IsEnding && !creature.IsPlayer)
        {
            return;
        }

        var creatureState = State.GetCreature(creature);
        var oldHp = creatureState.CurrentHp;
        creatureState.Heal(amount);
        var hpHealed = creatureState.CurrentHp - oldHp;
        if (hpHealed > 0)
        {
            // HealInternal activates live player hooks and raises Creature.Revived. Prediction tracks
            // the transition through shadow HP and history without changing live subscriptions.
            History.CreatureHealed(creature, hpHealed, wasRevived: oldHp == 0);
        }

        if (amount > 0m)
        {
            // The vanilla hook receives the requested amount, even when max HP caps the heal.
            HookMirrors.AfterCurrentHpChanged(this, creature, amount);
        }
    }

    /// <summary>Mirrors <see cref="OstyCmd.Summon"/> for an existing Osty.</summary>
    /// <remarks>
    /// Reviving the same creature reactivates damage redirection via its retained DieForYouPower.
    /// Creating a new pet and adding its listeners is unsupported and records incomplete prediction risk.
    /// </remarks>
    public void SummonOsty(Player summoner, decimal amount)
    {
        // ModifySummonAmount and AfterSummon have no base-game overrides.
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (amount == 0m)
        {
            return;
        }

        if (State.GetOsty(summoner) is not { } osty)
        {
            History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
            return;
        }

        if (osty.IsAlive)
        {
            GainMaxHp(osty.Creature, amount);
            return;
        }

        SetMaxHp(osty.Creature, amount);
        // AfterOstyRevived follows healing. Its only base-game listener, SandpitPower, repositions combat nodes.
        Heal(osty.Creature, amount);
    }

    /// <summary>Mirrors <see cref="CreatureCmd.SetMaxHp"/> and returns the actual change in max HP.</summary>
    public int SetMaxHp(Creature creature, decimal amount)
    {
        var state = State.GetCreature(creature);
        var oldMaxHp = state.MaxHp;
        var oldHp = state.CurrentHp;

        state.SetMaxHp(Math.Max(0m, amount));
        var newMaxHp = state.MaxHp;
        if (state.CurrentHp < oldHp)
        {
            History.HpClamped(creature, oldHp - state.CurrentHp);
        }

        if (newMaxHp == 0)
        {
            Kill(creature);
        }

        return newMaxHp - oldMaxHp;
    }

    /// <summary>Mirrors <see cref="CreatureCmd.GainMaxHp"/>.</summary>
    public void GainMaxHp(Creature creature, decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);

        var gained = SetMaxHp(creature, State.GetCreature(creature).MaxHp + amount);
        Heal(creature, gained);
    }

    /// <summary>Mirrors <see cref="CreatureCmd.LoseMaxHp"/>.</summary>
    public void LoseMaxHp(Creature creature, decimal amount, PredictedCard? cardSource)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var state = State.GetCreature(creature);
        var newMaxHp = state.MaxHp - amount;
        // Damage modifiers can prevent some of the excess loss. SetMaxHp then clamps the remainder
        // and records that loss separately so it still appears in the damage preview.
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

        SetMaxHp(creature, Math.Max(1m, newMaxHp));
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
