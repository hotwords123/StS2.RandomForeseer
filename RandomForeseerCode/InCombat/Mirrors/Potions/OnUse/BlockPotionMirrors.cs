using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.ValueProps;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class BlockPotionMirrors
{
    public static void BlockPotionOnUse(BlockPotion potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.GainBlock(context.Target!, potion.DynamicVars.Block);
    }

    public static void FortifierOnUse(Fortifier _, PotionOnUseMirrorContext context)
    {
        var target = context.Target!;
        var block = context.State.GetCreature(target).Block;
        context.Simulator.GainBlock(target, block * 2, ValueProp.Unpowered);
    }
}
