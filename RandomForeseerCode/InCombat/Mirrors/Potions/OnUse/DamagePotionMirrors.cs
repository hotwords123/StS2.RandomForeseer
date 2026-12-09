using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class DamagePotionMirrors
{
    public static void DamageSelectedTarget(PotionModel potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.Damage(context.Target!, potion.DynamicVars.Damage, potion.Owner.Creature);
    }

    public static void ExplosiveAmpouleOnUse(ExplosiveAmpoule potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.Damage(context.State.HittableEnemies, potion.DynamicVars.Damage, potion.Owner.Creature);
    }

    public static void FoulPotionOnUse(FoulPotion potion, PotionOnUseMirrorContext context)
    {
        var targets = context.State.Creatures.Where(creature => !creature.IsPet).ToArray();
        context.Simulator.Damage(targets, potion.DynamicVars.Damage, potion.Owner.Creature);
    }
}
