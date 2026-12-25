using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Potions.OnUse;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>Mirrors <see cref="PotionCmd.TryToProcure(PotionModel, Player, int)"/> for a random potion.</summary>
    public bool TryProcureRandomPotion(RandomPotionContext selection, Rng rng)
    {
        var potion = PotionFactoryMirrors.CreateRandomPotion(selection, rng, RunProviders);
        if (potion == null)
        {
            History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
            return false;
        }

        var player = selection.Player;
        if (!HookMirrors.ShouldProcurePotion(this, potion, player))
        {
            return false;
        }

        potion.Owner = player;
        History.PotionGenerated(potion);
        if (!State.TryAddPotion(player, potion))
        {
            return false;
        }

        if (!PotionFactoryMirrors.NotifyRandomPotionProcured(selection, potion, RunProviders))
        {
            History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        }

        HookMirrors.AfterPotionProcured(this, potion);
        return true;
    }

    /// <summary>Starts the prediction-relevant portion of one manual potion use.</summary>
    /// <param name="potion">The exact live mutable potion that anchors the prediction trace.</param>
    /// <param name="target">The explicit target, or <see langword="null"/> when vanilla may resolve the owner.</param>
    /// <param name="frame">The exact root potion-use frame when target validation succeeds.</param>
    /// <returns><see langword="true"/> when the simulated use starts; otherwise <see langword="false"/>.</returns>
    /// <remarks>
    /// Mirrors target completion from <see cref="PotionModel.EnqueueManualUse"/>. Pair the returned frame with the
    /// same simulator's history.
    /// </remarks>
    public bool ManualUse(
        PotionModel potion,
        Creature? target,
        [NotNullWhen(true)] out PredictionTraceFrame? frame)
    {
        if (potion.Usage == PotionUsage.Automatic)
        {
            frame = null;
            return false;
        }

        var owner = potion.Owner.Creature;
        if (target is null && potion.IsValidTarget(owner))
        {
            target = owner;
        }

        if (!potion.IsValidTarget(target))
        {
            frame = null;
            return false;
        }

        OnUseWrapper(potion, target, out frame);
        return true;
    }

    /// <summary>Mirrors <see cref="PotionModel.OnUseWrapper"/>.</summary>
    public void OnUseWrapper(PotionModel potion, Creature? target, out PredictionTraceFrame frame)
    {
        using var _ = PushActionSource(potion, PredictionActionKind.PotionUse);
        frame = CurrentFrame ?? throw new UnreachableException("No current frame after pushing action source.");

        State.RemoveUsedPotion(potion);
        HookMirrors.BeforePotionUsed(this, potion, target);

        using (State.GetPlayerCombatState(potion.Owner).BeginCardOrPotionEffect())
        {
            PotionOnUseMirrors.Invoke(this, potion, target);
        }

        if (State.GetCreature(potion.Owner.Creature).IsAlive)
        {
            HookMirrors.AfterPotionUsed(this, potion, target);
            CheckForEmptyHand(potion.Owner);
        }
    }
}
