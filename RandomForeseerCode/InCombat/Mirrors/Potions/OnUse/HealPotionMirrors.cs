using MegaCrit.Sts2.Core.Models.Potions;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class HealPotionMirrors
{
    public static void FairyInABottleOnUse(FairyInABottle _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer.Creature;
        var maxHp = context.State.GetCreature(target).MaxHp;
        context.Simulator.Heal(target, Math.Max(1m, maxHp * 0.3m));
    }
}
