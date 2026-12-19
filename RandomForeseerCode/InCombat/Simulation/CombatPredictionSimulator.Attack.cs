using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>
    /// Mirrors the prediction-relevant target and damage loop of <see cref="AttackCommand.Execute"/>.
    /// </summary>
    /// <remarks>
    /// Callers must already be inside the attacking card's or monster's prediction trace.
    /// </remarks>
    /// <exception cref="InvalidOperationException">Thrown when a required attacker, card source, or target mode is absent.</exception>
    public void ExecuteAttack(AttackCommand attackCommand)
    {
        if (attackCommand.Attacker is not { } attacker)
        {
            throw new InvalidOperationException("AttackCommand must have an attacker.");
        }

        // Prediction always mirrors a live-combat command, so the detached-combat exception in
        // AttackCommand.Execute does not apply here.
        if (IsOverOrEnding)
        {
            return;
        }

        var card = attackCommand.ModelSource as CardModel;
        if (card is null && attackCommand._sourceType != AttackCommand.SourceType.Monster)
        {
            throw new InvalidOperationException("AttackCommand simulation requires a card or monster source.");
        }

        if (!attackCommand.IsSingleTargeted && !attackCommand.IsMultiTargeted)
        {
            throw new InvalidOperationException("AttackCommand must be either single-targeted or multi-targeted.");
        }

        var attackerState = State.GetCreature(attacker);
        if (attackerState.IsDead)
        {
            return;
        }

        var wasAttacking = attackerState.IsAttacking;
        attackerState.IsAttacking = true;
        try
        {
            ExecuteAttackInternal(attackCommand, attackerState, card);
        }
        finally
        {
            attackerState.IsAttacking = wasAttacking;
        }

        if (!wasAttacking && attackerState.IsDead && attacker != _actingEnemy)
        {
            if (State.ContainsCreature(attacker) &&
                HookMirrors.ShouldCreatureBeRemovedFromCombatAfterDeath(this, attacker) &&
                attacker.Side == CombatSide.Enemy)
            {
                State.RemoveCreature(attacker);
            }

            RemoveAllPowersAfterDeath(attacker);
        }
    }

    /// <summary>Mirrors the hit loop and attack hooks in <see cref="AttackCommand.ExecuteInternal"/>.</summary>
    private void ExecuteAttackInternal(AttackCommand attackCommand, SimCreatureState attackerState, CardModel? card)
    {
        var attacker = attackerState.Creature;
        HookMirrors.BeforeAttack(this, attackCommand);

        var hitCount = HookMirrors.ModifyAttackHitCount(this, attackCommand, attackCommand._hitCount);

        var cardSource = card is null ? null : State.FindCard(card) ?? new PredictedCard(card);

        for (var i = 0; i < hitCount; i++)
        {
            if (attackerState.IsDead)
            {
                break;
            }

            var validTargets = GetPossibleAttackTargets(attackCommand)
                .Where(creature => State.GetCreature(creature).IsAlive)
                .ToList();
            if (validTargets.Count == 0)
            {
                break;
            }

            var singleTarget = SelectSingleAttackTarget(attackCommand, validTargets);
            if (attackCommand.IsRandomlyTargeted && singleTarget == null)
            {
                break;
            }

            // The reviewed vanilla _afterAttackerAnim and _beforeDamage callbacks only affect presentation.
            // Recheck that assumption when adding commands with custom callbacks.
            var results = Damage(
                singleTarget != null ? [singleTarget] : validTargets,
                GetAttackDamageAmount(attackCommand, cardSource, singleTarget),
                attackCommand.DamageProps,
                attacker,
                cardSource,
                attackCommand.CardPlay);
            attackCommand.AddResultsInternal(results);
        }

        History.CreatureAttacked(
            attacker,
            attackCommand.Results.SelectMany(results => results).ToArray());

        HookMirrors.AfterAttack(this, attackCommand);
    }

    /// <summary>
    /// Mirrors <see cref="AttackCommand.CreateContextAsync"/>.
    /// </summary>
    public SimAttackContext CreateAttackContext(CardPlay cardPlay) => SimAttackContext.Create(this, cardPlay);

    // Mirrors AttackCommand.GetPossibleTargets but uses the simulator's state instead of the real CombatState.
    // Precondition: Execute has already verified that the command has an attacker and a target mode.
    private IReadOnlyList<Creature> GetPossibleAttackTargets(AttackCommand attackCommand)
    {
        if (attackCommand.Attacker is not { } attacker)
        {
            throw new InvalidOperationException("AttackCommand must have an attacker.");
        }

        if (attackCommand.SingleTarget is { } target)
        {
            return [target];
        }

        if (attackCommand.IsMultiTargeted)
        {
            return attackCommand._sourceType switch
            {
                AttackCommand.SourceType.Monster => State.PlayerCreatures,
                _ => State.GetOpponentsOf(attacker)
            };
        }

        throw new InvalidOperationException("AttackCommand must be either single-targeted or multi-targeted.");
    }

    private Creature? SelectSingleAttackTarget(AttackCommand attackCommand, List<Creature> validTargets)
    {
        if (!attackCommand.IsRandomlyTargeted)
        {
            return validTargets.Count == 1 ? validTargets[0] : null;
        }

        if (!attackCommand._doesRandomTargetingAllowDuplicates)
        {
            var previousReceivers = attackCommand.Results
                .SelectMany(results => results)
                .Select(result => result.Receiver)
                .ToHashSet();
            validTargets = validTargets
                .Where(creature => !previousReceivers.Contains(creature))
                .ToList();

            if (validTargets.Count == 0)
            {
                Entry.Logger.Warn("No valid targets available for randomly-targeted attack.");
                History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                return null;
            }
        }

        return SelectRandomTarget(validTargets, attackCommand.ModelSource);
    }

    /// <summary>Uses the current mirror as the source unless a command supplies its own model.</summary>
    public Creature? SelectRandomTarget(IReadOnlyList<Creature> candidates, AbstractModel? source = null) =>
        SelectRandomTarget(candidates, out _, source);

    /// <summary>Distinguishes a skipped effect from an empty list so callers do not reroll the target.</summary>
    public Creature? SelectRandomTarget(
        IReadOnlyList<Creature> candidates,
        out bool omitted,
        AbstractModel? source = null)
    {
        omitted = candidates.Count > 1 && OmitRandomTargetEffects;
        if (omitted)
        {
            History.RecordRisk(PredictionRiskReason.RandomTargetEffectOmitted);
            return null;
        }

        if (_decisionProviders != null && candidates.Count > 0 && (source ?? GetTargetSource()) is { } model)
        {
            var decision = _decisionProviders.Invoke(
                new RandomTargetContext(model, candidates),
                static (provider, context) => provider.PickTarget(context));

            switch (decision.Kind)
            {
                case DecisionKind.Handled:
                    return decision.Value;

                case DecisionKind.Unsupported:
                    omitted = true;
                    History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                    return null;
            }
        }

        return Rng.CombatTargets.NextItem(candidates);
    }

    private AbstractModel? GetTargetSource()
    {
        // Card traces identify the original for history ownership. Providers need the current preview.
        var source = CurrentFrame?.Source;
        return source is CardModel card ? State.FindCard(card)?.Preview ?? card : source;
    }

    private decimal GetAttackDamageAmount(
        AttackCommand attackCommand,
        PredictedCard? cardSource,
        Creature? singleTarget)
    {
        if (attackCommand._calculatedDamageVar is { } calculatedDamageVar)
        {
            ArgumentNullException.ThrowIfNull(cardSource);
            return calculatedDamageVar.InvokeCalculate(this, cardSource, singleTarget);
        }

        return attackCommand._damagePerHit;
    }
}
