using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Players;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    // Mirrors PlayerCmd.GainEnergy.
    public void GainEnergy(Player player, decimal amount)
    {
        if (IsEnding || amount <= 0m)
        {
            return;
        }

        var modifiedAmount = HookMirrors.ModifyEnergyGain(this, player, amount, out var modifiers);
        // Mirrors PlayerCmd.GainEnergy's value hook. AfterModifyingEnergyGain is
        // intentionally not mirrored: reviewed vanilla listeners only flash UI and
        // do not mutate prediction-relevant state.
        _ = modifiers;

        if (modifiedAmount > 0m)
        {
            State.GetPlayerCombatState(player).GainEnergy(modifiedAmount);
        }
    }

    // Mirrors PlayerCmd.LoseEnergy.
    public void LoseEnergy(Player player, decimal amount)
    {
        if (IsEnding || amount <= 0m)
        {
            return;
        }

        State.GetPlayerCombatState(player).LoseEnergy(amount);
    }

    /// <summary>Mirrors <see cref="PlayerCmd.GainStars"/>.</summary>
    public void GainStars(Player player, decimal amount)
    {
        if (IsOverOrEnding || !HookMirrors.ShouldGainStars(this, amount, player))
        {
            return;
        }

        var state = State.GetPlayerCombatState(player);
        var previousStars = state.Stars;
        state.GainStars(amount);
        if (state.Stars != previousStars)
        {
            History.StarsModified(player, state.Stars - previousStars);
        }

        HookMirrors.AfterStarsGained(this, (int)amount, player);
    }
}
