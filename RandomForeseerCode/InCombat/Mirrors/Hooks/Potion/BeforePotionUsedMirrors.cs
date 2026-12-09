using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Potion;

using Registry = MethodMirrorRegistry<AbstractModel, BeforePotionUsedMirrorContext>;

/// <summary>Mirrors <see cref="Hook.BeforePotionUsed"/>.</summary>
internal static class BeforePotionUsedMirrors
{
    private static readonly MirrorMethodSpec BeforePotionUsed = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforePotionUsed),
        [typeof(PotionModel), typeof(Creature)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, BeforePotionUsedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(BeforePotionUsed);
        registry.Register<SurroundedPower>(SurroundedPowerMirrors.BeforePotionUsed);
        return registry;
    }
}

internal sealed class BeforePotionUsedMirrorContext : CombatMirrorContext
{
    public required PotionModel Potion { get; init; }

    public required Creature? Target { get; init; }
}
