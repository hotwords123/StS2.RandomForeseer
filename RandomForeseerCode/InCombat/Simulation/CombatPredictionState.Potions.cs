using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionState
{
    private readonly Dictionary<Player, PotionModel?[]> _potionSlots = [];

    /// <summary>Mirrors <see cref="Player.Potions"/> in slot order.</summary>
    public IEnumerable<PotionModel> GetPotions(Player player) => GetPotionSlots(player).OfType<PotionModel>();

    /// <summary>Mirrors <see cref="Player.HasOpenPotionSlots"/>.</summary>
    public bool HasOpenPotionSlots(Player player) => GetPotionSlots(player).Any(potion => potion is null);

    /// <summary>Mirrors <see cref="Player.AddPotionInternal"/> when assigning the first free slot.</summary>
    public bool TryAddPotion(Player player, PotionModel potion)
    {
        var slots = GetMutablePotionSlots(player);
        var slot = Array.IndexOf(slots, null);
        if (slot < 0)
        {
            return false;
        }

        slots[slot] = potion;
        return true;
    }

    /// <summary>Mirrors <see cref="PotionModel.RemoveBeforeUse"/>.</summary>
    public void RemoveUsedPotion(PotionModel potion)
    {
        var slots = GetMutablePotionSlots(potion.Owner);
        var slot = Array.IndexOf(slots, potion);
        if (slot >= 0)
        {
            slots[slot] = null;
        }
    }

    private IReadOnlyList<PotionModel?> GetPotionSlots(Player player) =>
        _potionSlots.TryGetValue(player, out var slots) ? slots : player.PotionSlots;

    private PotionModel?[] GetMutablePotionSlots(Player player)
    {
        if (!_potionSlots.TryGetValue(player, out var slots))
        {
            slots = [.. player.PotionSlots];
            _potionSlots.Add(player, slots);
        }

        return slots;
    }
}
