using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using OutOfCombatHooks = RandomForeseer.OutOfCombat.Mirrors.HookMirrors;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class EntropicBrewMirrors
{
    public static void OnUse(EntropicBrew _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer;
        var rng = context.Rng.ForPlayer(target).NonCombatGeneration;
        Rng? fullBeltRng = null;
        var capacity = target.PotionSlots.Count;

        for (var generated = 0; generated < capacity; generated++)
        {
            var hasOpenSlot = context.State.HasOpenPotionSlots(target);
            var generationRng = hasOpenSlot ? rng : (fullBeltRng ??= rng.Clone());
            var potion = PotionFactory.CreateRandomPotionOutOfCombat(target, generationRng).ToMutable();
            if (!context.Simulator.TryProcurePotion(potion, target) && hasOpenSlot)
            {
                return;
            }
        }
    }

    /// <summary>Generates potion reward models without advancing real RNG or mutating potion slots.</summary>
    /// <param name="target">The player whose potion pool and belt capacity apply.</param>
    /// <param name="rng">A prediction-owned clone of the target player's non-combat-generation RNG.</param>
    public static IReadOnlyList<PotionModel> Generate(Player target, Rng rng)
    {
        // The player may discard existing potions before drinking Entropic Brew, so preserve the existing
        // presentation policy of showing enough future results to fill the entire belt rather than only open slots.
        List<PotionModel> potions = [];
        for (var slot = 0; slot < target.PotionSlots.Count; slot++)
        {
            var potion = PotionFactory.CreateRandomPotionOutOfCombat(target, rng);
            if (!OutOfCombatHooks.ShouldProcurePotion(potion.ToMutable(), target))
            {
                break;
            }

            potions.Add(potion);
        }

        return potions;
    }
}
