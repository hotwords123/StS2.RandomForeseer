using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class PowerApplicationCardMirrors
{
    public static void BlightStrikeOnPlay(BlightStrike card, CardOnPlayMirrorContext context)
    {
        var attack = DamageCmd.Attack(card.DynamicVars.Damage.BaseValue)
            .FromCard(card, context.CardPlay)
            .Targeting(context.Target);
        attack.Simulate(context.Simulator);

        var totalDamage = attack.Results.SelectMany(hit => hit).Sum(result => result.TotalDamage);
        context.ApplyPower<DoomPower>(context.Target, totalDamage);
    }

    public static void BouncingFlaskOnPlay(BouncingFlask card, CardOnPlayMirrorContext context)
    {
        for (var i = 0; i < card.DynamicVars.Repeat.IntValue; i++)
        {
            if (context.Simulator.SelectRandomTarget(context.State.HittableEnemies) is { } target)
            {
                context.ApplyPower<PoisonPower>(target, card.DynamicVars.Poison.BaseValue);
            }
        }
    }

    public static void BraceOnPlay(Brace card, CardOnPlayMirrorContext context)
    {
        var count = context.ResolveEnergyXValue();
        for (var i = 0; i < count; i++)
        {
            context.ApplyPower<AimPower>(card.Owner.Creature);
        }
    }

    public static void BubbleBubbleOnPlay(BubbleBubble card, CardOnPlayMirrorContext context)
    {
        var target = context.Target;
        if (context.State.HasPower<PoisonPower>(target))
        {
            context.ApplyPower<PoisonPower>(target);
        }
    }

    public static void CrushUnderOnPlay(CrushUnder card, CardOnPlayMirrorContext context)
    {
        var enemies = context.State.HittableEnemies;

        context.AttackAllOpponents();
        context.ApplyPower<CrushUnderPower>(enemies, card.DynamicVars["StrengthLoss"].BaseValue);
    }

    public static void DyingStarOnPlay(DyingStar card, CardOnPlayMirrorContext context)
    {
        var enemies = context.State.HittableEnemies;

        context.AttackAllOpponents();
        foreach (var enemy in enemies)
        {
            context.ApplyPower<DyingStarPower>(enemy, card.DynamicVars["StrengthLoss"].BaseValue);
        }
    }

    public static void DominateOnPlay(Dominate card, CardOnPlayMirrorContext context)
    {
        context.ApplyPower<VulnerablePower>(context.Target);
        var vulnerable = context.State.GetPowerAmount<VulnerablePower>(context.Target);
        context.ApplyPower<StrengthPower>(card.Owner.Creature, vulnerable);
    }

    public static void EndOfDaysOnPlay(EndOfDays card, CardOnPlayMirrorContext context)
    {
        foreach (var target in context.State.HittableEnemies)
        {
            context.ApplyPower<DoomPower>(target);
        }

        DoomPowerMirrors.KillDoomedCreatures(context.Simulator, context.State.HittableEnemies);
    }

    public static void ExposeOnPlay(Expose card, CardOnPlayMirrorContext context)
    {
        var amount = card.DynamicVars["Power"].IntValue;
        context.Simulator.LoseBlock(context.Target, context.State.GetCreature(context.Target).Block, card.Owner.Creature);
        context.Simulator.RemovePower<ArtifactPower>(context.Target);
        context.ApplyPower<VulnerablePower>(context.Target, amount);
    }

    public static void GoForTheEyesOnPlay(GoForTheEyes card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var target = context.Target;
        if (target.Monster?.IntendsToAttack == true && !context.State.GetCreature(target).NextMoveIsStunned)
        {
            context.ApplyPower<WeakPower>(target);
        }
    }

    public static void HangOnPlay(Hang card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var currentAmount = context.State.GetPowerAmount<HangPower>(context.Target);
        var increment = Math.Clamp(Really.bigNumber - currentAmount, 0, Math.Max(2, currentAmount));
        context.ApplyPower<HangPower>(context.Target, increment);
    }

    public static void HighFiveOnPlay(HighFive card, CardOnPlayMirrorContext context)
    {
        if (card.Owner.Osty is not { } osty || !context.State.GetCreature(osty).IsAlive)
        {
            return;
        }

        DamageCmd.Attack(card.DynamicVars.OstyDamage.BaseValue)
            .FromOsty(osty, card, context.CardPlay)
            .TargetingAllOpponents(context.CombatState)
            .Simulate(context.Simulator);

        context.ApplyPower<VulnerablePower>(context.State.HittableEnemies);
    }

    public static void MadScienceSappingOnPlay(MadScience card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        ApplyWeakAndVulnerable(
            context,
            context.Target,
            card.DynamicVars["SappingWeak"].BaseValue,
            card.DynamicVars["SappingVulnerable"].BaseValue);
    }

    public static void KiRestOnPlay(KiRest card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner;
        context.ApplyPower<EnergyNextTurnPower>(owner.Creature, card.DynamicVars.Energy.IntValue);

        if (MelodyMirrors.HasMelody(context.Simulator, owner, CardTag.Wah) ||
            MelodyMirrors.HasMelody(context.Simulator, owner, CardTag.Cho))
        {
            context.ApplyPower<RetainHandPower>(owner.Creature, 1);
        }
    }

    public static void MalaiseOnPlay(Malaise card, CardOnPlayMirrorContext context)
    {
        var amount = context.ResolveEnergyXValue() + (card.IsUpgraded ? 1 : 0);
        var target = context.Target;

        context.ApplyPower<StrengthPower>(target, -amount);
        context.ApplyPower<WeakPower>(target, amount);
    }

    public static void MiseryOnPlay(Misery card, CardOnPlayMirrorContext context)
    {
        var debuffs = context.State.GetPowers(context.Target)
            .Select(power => (Power: power, Amount: context.State.GetPowerAmount(power)))
            .Where(entry => entry.Power.GetTypeForAmount(entry.Amount) == PowerType.Debuff)
            .Select(entry =>
            {
                var snapshot = (PowerModel)entry.Power.ClonePreservingMutability();
                snapshot._amount = entry.Amount;
                return entry with { Power = snapshot };
            })
            .ToArray();

        // The temporary power reapplies its own modifier. Fold it out of the underlying debuff's transfer amount.
        foreach (var (power, amount) in debuffs)
        {
            if (power is not ITemporaryPower temporary)
            {
                continue;
            }

            var underlyingId = temporary.InternallyAppliedPower.Id;
            var underlyingIndex = Array.FindIndex(debuffs, entry => entry.Power.Id == underlyingId);
            if (underlyingIndex >= 0)
            {
                debuffs[underlyingIndex].Amount += amount;
            }
        }

        context.AttackSingle();

        foreach (var enemy in context.State.HittableEnemies)
        {
            if (enemy == context.Target)
            {
                continue;
            }

            foreach (var (power, amount) in debuffs)
            {
                if (amount == 0)
                {
                    continue;
                }

                var applier = power.Applier;
                var existing = context.Simulator.FindExistingInstanceForStacking(power, enemy, applier);
                if (existing is not null)
                {
                    context.Simulator.ModifyPowerAmount(existing, amount, applier, context.Card);
                }
                else
                {
                    var copy = (PowerModel)power.ClonePreservingMutability();
                    context.Simulator.ApplyPower(copy, enemy, amount, applier, context.Card);
                }
            }
        }
    }

    public static void MoltenFistOnPlay(MoltenFist card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        if (!context.State.GetCreature(context.Target).IsAlive ||
            context.State.GetPower<VulnerablePower>(context.Target) is not { } vulnerable)
        {
            return;
        }

        var amount = context.State.GetPowerAmount(vulnerable);
        if (amount > 0)
        {
            context.ApplyPower<VulnerablePower>(context.Target, amount);
        }
    }

    public static void NailOnPlay(Nail card, CardOnPlayMirrorContext context)
    {
        // Arrow placement is live. Earlier shots or dislodges in the prediction cannot change this check.
        if (!ArrowCmd.CreatureIsImpaledByArrow(context.Target))
        {
            return;
        }

        context.AttackSingle();

        var amount = card.DynamicVars["Power"].BaseValue;
        ApplyWeakAndVulnerable(context, context.Target, amount, amount);
    }

    public static void NegativePulseOnPlay(NegativePulse card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);

        foreach (var target in context.State.HittableEnemies)
        {
            context.ApplyPower<DoomPower>(target);
        }
    }

    public static void NoEscapeOnPlay(NoEscape card, CardOnPlayMirrorContext context)
    {
        var amount = context.Calculate(card.DynamicVars[NoEscape._calculatedDoomKey]);
        context.ApplyPower<DoomPower>(context.Target, amount);
    }

    public static void OutbreakOnPlay(Outbreak card, CardOnPlayMirrorContext context)
    {
        context.ApplyPower<PoisonPower>(context.State.HittableEnemies);

        foreach (var target in context.State.HittableEnemies)
        {
            if (context.State.GetPower<PoisonPower>(target) is { } poison)
            {
                PoisonPowerMirrors.Trigger(poison, context.Simulator);
            }
        }
    }

    public static void PiercingWailOnPlay(PiercingWail card, CardOnPlayMirrorContext context)
    {
        foreach (var target in context.State.HittableEnemies)
        {
            context.ApplyPower<PiercingWailPower>(target, card.DynamicVars["StrengthLoss"].BaseValue);
        }
    }

    public static void ResonanceOnPlay(Resonance card, CardOnPlayMirrorContext context)
    {
        context.ApplyPower<StrengthPower>(card.Owner.Creature, card.DynamicVars["StrengthPower"].IntValue);
        context.ApplyPower<StrengthPower>(context.State.HittableEnemies, -1m);
    }

    public static void ShockwaveOnPlay(Shockwave card, CardOnPlayMirrorContext context)
    {
        var amount = card.DynamicVars["Power"].IntValue;
        foreach (var target in context.State.HittableEnemies)
        {
            ApplyWeakAndVulnerable(context, target, amount, amount);
        }
    }

    public static void ShowOffOnPlay(ShowOff card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner.Creature;
        context.ApplyPower<AimPower>(owner);
        if (context.ApplyPower<ShowOffPower>(owner) is ShowOffPower power)
        {
            power.ShowOffInstance = card;
        }
    }

    public static void SynchronizeOnPlay(Synchronize card, CardOnPlayMirrorContext context)
    {
        var amount = context.Calculate(card.DynamicVars[Synchronize._calculatedFocusKey]);
        context.ApplyPower<SynchronizePower>(card.Owner.Creature, amount);
    }

    public static void TheBombOnPlay(TheBomb card, CardOnPlayMirrorContext context)
    {
        var power = context.Simulator.ApplyPower<TheBombPower>(
            card.Owner.Creature,
            card.DynamicVars[TheBomb._turnsKey].BaseValue,
            card.Owner.Creature,
            context.Card);

        // TheBombPower is instanced, so the returned power is prediction-owned.
        power?.SetDamage(card.DynamicVars[TheBomb._bombDamageKey].BaseValue);
    }

    public static void TheHangedManOnPlay(TheHangedMan card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner.Creature;
        context.LoseOwnerHp();
        context.Simulator.ApplyPower<ExtraTurnPower>(owner, 1m, owner, cardSource: null);
    }

    public static void UprootOnPlay(Uproot card, CardOnPlayMirrorContext context)
    {
        if (!ArrowCmd.CreatureIsImpaledByPlayersArrow(context.Target, card.Owner))
        {
            return;
        }

        // ArrowCmd.DislodgeArrow would mutate arrows/powers and dispatch their lifecycle before this application.
        context.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        context.ApplyPower<VulnerablePower>(context.Target);
    }

    private static void ApplyWeakAndVulnerable(
        CardOnPlayMirrorContext context,
        Creature target,
        decimal weakAmount,
        decimal vulnerableAmount)
    {
        context.ApplyPower<WeakPower>(target, weakAmount);
        context.ApplyPower<VulnerablePower>(target, vulnerableAmount);
    }
}
