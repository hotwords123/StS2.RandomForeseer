using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Potion;

using Registry = MethodMirrorRegistry<AbstractModel, AfterPotionProcuredMirrorContext>;

/// <summary>Mirrors <see cref="Hook.AfterPotionProcured"/>.</summary>
internal static class AfterPotionProcuredMirrors
{
    private static readonly MirrorMethodSpec AfterPotionProcured = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterPotionProcured),
        [typeof(PotionModel)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterPotionProcuredMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterPotionProcured);
        registry.Register<BeltBuckle>(BeltBuckleMirrors.AfterPotionProcured);
        return registry;
    }
}

internal sealed class AfterPotionProcuredMirrorContext : CombatMirrorContext
{
    public required PotionModel Potion { get; init; }
}
