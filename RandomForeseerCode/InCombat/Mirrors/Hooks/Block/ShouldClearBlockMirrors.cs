using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Block;

using Registry = MethodMirrorRegistry<AbstractModel, ShouldClearBlockMirrorContext, bool>;

internal static class ShouldClearBlockMirrors
{
    private static readonly MirrorMethodSpec ShouldClearBlock = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ShouldClearBlock), [typeof(Creature)]);

    private static readonly Registry Registry = CreateRegistry();

    public static bool Invoke(AbstractModel listener, ShouldClearBlockMirrorContext context)
    {
        return Registry.Invoke(listener, context, true).Value;
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(ShouldClearBlock);
        registry.Register<BarricadePower>(HandleOwnerPower);
        registry.Register<BlurPower>(HandleOwnerPower);
        registry.Register<BurrowedPower>(HandleOwnerPower);
        registry.Register<SturdyClamp>(HandleSturdyClamp);
        return registry;
    }

    private static bool HandleOwnerPower(PowerModel power, ShouldClearBlockMirrorContext context)
    {
        return power.Owner != context.Creature || !context.StateStore.GetPowerAmount(power).IsActive;
    }

    private static bool HandleSturdyClamp(SturdyClamp relic, ShouldClearBlockMirrorContext context)
    {
        return relic.Owner.Creature != context.Creature;
    }
}

internal sealed class ShouldClearBlockMirrorContext : CombatMirrorContext
{
    public required Creature Creature { get; init; }
}
