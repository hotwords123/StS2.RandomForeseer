using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using OutOfCombatHooks = RandomForeseer.OutOfCombat.Mirrors.HookMirrors;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class MiscPotionMirrors
{
    public static void BoneBrewOnUse(BoneBrew potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.SummonOsty(context.TargetPlayer, potion.DynamicVars.Summon.BaseValue);
    }

    public static void DistilledChaosOnUse(DistilledChaos potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.AutoPlayFromDrawPile(
            context.TargetPlayer,
            potion.DynamicVars.Repeat.IntValue,
            CardPilePosition.Top);
    }

    public static void EntropicBrewOnUse(EntropicBrew _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer;
        var rng = context.Rng.ForPlayer(target).NonCombatGeneration;
        Rng? fullBeltRng = null;
        var capacity = target.PotionSlots.Count;

        for (var generated = 0; generated < capacity; generated++)
        {
            var hasOpenSlot = context.State.HasOpenPotionSlots(target);
            // Extra results show what freeing slots before use would yield. Keep those rolls out of later effects.
            var generationRng = hasOpenSlot ? rng : (fullBeltRng ??= rng.Clone());
            var potion = PotionFactoryMirrors.CreateRandomPotionOutOfCombat(target, generationRng).ToMutable();
            if (!context.Simulator.TryProcurePotion(potion, target) && hasOpenSlot)
            {
                return;
            }
        }
    }

    public static void EssenceOfDarknessOnUse(EssenceOfDarkness _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer;
        var capacity = context.State.GetPlayerCombatState(target).OrbQueue.Capacity;
        context.Simulator.OrbChannel<DarkOrb>(target, capacity);
    }

    public static void FairyInABottleOnUse(FairyInABottle _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer.Creature;
        var maxHp = context.State.GetCreature(target).MaxHp;
        context.Simulator.Heal(target, Math.Max(1m, maxHp * 0.3m));
    }

    /// <summary>Generates potion reward models without advancing real RNG or mutating potion slots.</summary>
    /// <param name="target">The player whose potion pool and belt capacity apply.</param>
    /// <param name="rng">A prediction-owned clone of the target player's non-combat-generation RNG.</param>
    public static IReadOnlyList<PotionModel> GenerateEntropicBrewPotions(Player target, Rng rng)
    {
        // The player may discard existing potions before drinking Entropic Brew, so preserve the existing
        // presentation policy of showing enough future results to fill the entire belt rather than only open slots.
        List<PotionModel> potions = [];
        for (var slot = 0; slot < target.PotionSlots.Count; slot++)
        {
            var potion = PotionFactoryMirrors.CreateRandomPotionOutOfCombat(target, rng);
            if (!OutOfCombatHooks.ShouldProcurePotion(potion.ToMutable(), target))
            {
                break;
            }

            potions.Add(potion);
        }

        return potions;
    }

    public static void RadiantTinctureOnUse(RadiantTincture potion, PotionOnUseMirrorContext context)
    {
        var player = context.TargetPlayer;
        context.Simulator.GainEnergy(player, potion.DynamicVars.Energy.IntValue);
        context.Simulator.ApplyPower<RadiancePower>(
            player.Creature,
            potion.DynamicVars[nameof(RadiancePower)].BaseValue,
            potion.Owner.Creature,
            cardSource: null);
    }
}
