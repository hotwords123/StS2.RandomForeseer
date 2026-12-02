using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>
    /// Mirrors <see cref="PowerCmd.Apply{T}(PlayerChoiceContext, IEnumerable{Creature}, decimal, Creature, CardModel, bool)"/>.
    /// </summary>
    public IReadOnlyList<T> ApplyPower<T>(
        IReadOnlyList<Creature> targets,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource)
        where T : PowerModel
    {
        List<T> powers = [];

        foreach (var target in targets)
        {
            if (ApplyPower<T>(target, amount, applier, cardSource) is { } power)
            {
                powers.Add(power);
            }
        }

        return powers;
    }

    /// <summary>
    /// Mirrors <see cref="PowerCmd.Apply{T}(PlayerChoiceContext, Creature, decimal, Creature, CardModel, bool)"/>.
    /// </summary>
    public T? ApplyPower<T>(Creature target, decimal amount, Creature? applier, PredictedCard? cardSource)
        where T : PowerModel
    {
        if (IsEnding || !State.GetCreature(target).CanReceivePowers)
        {
            return null;
        }

        var canonicalPower = ModelDb.Power<T>();
        var power = FindExistingInstanceForStacking(canonicalPower, target, applier);
        if (power is null)
        {
            power = canonicalPower.ToMutable();
            ApplyPower(power, target, amount, applier, cardSource);
        }
        else if (ModifyPowerAmount(power, amount, applier, cardSource) == 0)
        {
            power = null;
        }

        return power as T;
    }

    /// <summary>
    /// Mirrors <see cref="PowerCmd.Apply(PlayerChoiceContext, PowerModel, Creature, decimal, Creature?, CardModel?, bool)"/>.
    /// </summary>
    /// <remarks>The supplied power must be a detached, prediction-owned mutable instance.</remarks>
    public void ApplyPower(
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource)
    {
        if (IsEnding || amount == 0m || !State.GetCreature(target).CanReceivePowers)
        {
            return;
        }

        var existingPower = FindExistingInstanceForStacking(power, target, applier);
        if (existingPower is not null)
        {
            ModifyPowerAmount(existingPower, amount, applier, cardSource);
            return;
        }

        power.AssertMutable();
        power.Applier = applier;
        var modifiedAmount = ResolvePowerAmountChange(
            power, target, amount, applier, cardSource, out var givenModifiers, out var receivedModifiers);

        if (State.Players.Count > 1 && target.IsEnemy && power.ShouldScaleInMultiplayer)
        {
            modifiedAmount = power.GetScaledAmountForMultiplayer(
                State.CombatState,
                applier,
                modifiedAmount,
                target,
                cardSource?.Preview);
        }

        PowerAppliedMirrors.InvokeBefore(this, power, target, modifiedAmount, applier, cardSource);

        if (!State.GetCreature(target).CanReceivePowers)
        {
            return;
        }

        // PowerModel.ApplyInternal would set Owner/Amount and mutate the live power collection.
        // Keep only the shadow amount; collection membership, history and duration remain unmodeled.
        if (modifiedAmount != 0m)
        {
            StateStore.GetPowerAmount(power).Amount = Math.Clamp((int)modifiedAmount, -999999999, 999999999);
            History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        }

        AfterModifyingPowerAmount(power, givenModifiers, receivedModifiers);

        if (modifiedAmount == 0m)
        {
            return;
        }

        PowerAppliedMirrors.InvokeAfter(this, power, target, modifiedAmount, applier, cardSource);
        HookMirrors.AfterPowerAmountChanged(this, power, modifiedAmount, target, applier, cardSource);
    }

    /// <summary>Mirrors <see cref="PowerCmd.Decrement"/>.</summary>
    public void DecrementPower(PowerModel power)
    {
        ModifyPowerAmount(power, -1, null, null);
    }

    /// <summary>
    /// Mirrors <see cref="PowerCmd.ModifyAmount"/>.
    /// </summary>
    public int ModifyPowerAmount(PowerModel power, decimal offset, Creature? applier, PredictedCard? cardSource)
    {
        if (IsEnding)
        {
            return 0;
        }

        var owner = power.Owner;
        if (!State.Creatures.Contains(owner))
        {
            return 0;
        }

        var modifiedOffset = ResolvePowerAmountChange(
            power, owner, offset, applier, cardSource, out var givenModifiers, out var receivedModifiers);

        // Mirror PowerModel.SetAmount in shadow state without firing live model events.
        // PowerReceived history and value hooks that read live amounts remain unmodeled.
        var powerState = StateStore.GetPowerAmount(power);
        var newAmount = powerState.Amount + (int)modifiedOffset;
        powerState.Amount = Math.Clamp(newAmount, -999999999, 999999999);
        if ((int)modifiedOffset != 0)
        {
            History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        }

        AfterModifyingPowerAmount(power, givenModifiers, receivedModifiers);
        if ((int)modifiedOffset != 0)
        {
            HookMirrors.AfterPowerAmountChanged(this, power, modifiedOffset, owner, applier, cardSource);
        }

        // PowerModel.ShouldRemoveDueToAmount reads the amount after the hooks have run.
        if (power.AllowNegative ? powerState.Amount == 0 : powerState.Amount <= 0)
        {
            RemovePower(power);
        }

        return newAmount;
    }

    /// <summary>
    /// Mirrors <see cref="PowerCmd.Remove{T}(Creature)"/>.
    /// </summary>
    public void RemovePower<T>(Creature creature) where T : PowerModel
    {
        RemovePower(State.GetPower<T>(creature));
    }

    /// <summary>
    /// Mirrors <see cref="PowerCmd.Remove(PowerModel)"/>.
    /// </summary>
    public void RemovePower(PowerModel? power)
    {
        if (power is null || !State.MarkPowerRemoved(power))
        {
            return;
        }

        AfterPowerRemovedMirrors.Invoke(this, power, power.Owner);
    }

    /// <summary>Mirrors <see cref="PowerCmd.FindExistingInstanceForStacking"/>.</summary>
    private PowerModel? FindExistingInstanceForStacking(PowerModel power, Creature target, Creature? applier)
    {
        var powers = State.GetPowers(target);
        return power.InstanceType switch
        {
            PowerInstanceType.Instanced => null,
            PowerInstanceType.InstancedPerApplier =>
                powers.FirstOrDefault(p => p.Id == power.Id && p.Applier == applier),
            PowerInstanceType.None => powers.FirstOrDefault(p => p.Id == power.Id),
            _ => throw new ArgumentOutOfRangeException(nameof(power.InstanceType))
        };
    }

    private decimal ResolvePowerAmountChange(
        PowerModel power,
        Creature target,
        decimal amount,
        Creature? applier,
        PredictedCard? cardSource,
        out List<AbstractModel>? givenModifiers,
        out List<AbstractModel> receivedModifiers)
    {
        HookMirrors.BeforePowerAmountChanged(this, power, amount, target, applier, cardSource);

        givenModifiers = null;
        if (applier is not null && State.Creatures.Contains(applier))
        {
            amount = HookMirrors.ModifyPowerAmountGiven(
                this, power, applier, amount, target, cardSource, out givenModifiers);
        }

        amount = HookMirrors.ModifyPowerAmountReceived(
            this, power, target, amount, applier, out receivedModifiers);
        return amount;
    }

    private void AfterModifyingPowerAmount(
        PowerModel power,
        List<AbstractModel>? givenModifiers,
        List<AbstractModel> receivedModifiers)
    {
        if (givenModifiers is not null)
        {
            HookMirrors.AfterModifyingPowerAmountGiven(this, givenModifiers, power);
        }

        HookMirrors.AfterModifyingPowerAmountReceived(this, receivedModifiers, power);
    }

    /// <summary>Mirrors <see cref="Creature.RemoveAllPowersAfterDeath"/> and its callers' removal callbacks.</summary>
    private void RemoveAllPowersAfterDeath(Creature creature)
    {
        var removed = State.GetPowers(creature)
            .Where(power =>
                power.ShouldPowerBeRemovedAfterOwnerDeath() &&
                HookMirrors.ShouldPowerBeRemovedOnDeath(this, power))
            .ToArray();

        // Vanilla detaches the entire batch before invoking any AfterRemoved callbacks.
        foreach (var power in removed)
        {
            State.MarkPowerRemoved(power);
        }

        foreach (var power in removed)
        {
            AfterPowerRemovedMirrors.Invoke(this, power, creature);
        }
    }
}
