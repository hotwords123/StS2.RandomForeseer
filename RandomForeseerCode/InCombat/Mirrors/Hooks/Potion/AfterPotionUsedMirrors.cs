using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Potion;

using Registry = MethodMirrorRegistry<AbstractModel, AfterPotionUsedMirrorContext>;

/// <summary>Mirrors <see cref="Hook.AfterPotionUsed"/>.</summary>
internal static class AfterPotionUsedMirrors
{
    private static readonly MirrorMethodSpec AfterPotionUsed = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterPotionUsed),
        [typeof(PotionModel), typeof(Creature)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterPotionUsedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterPotionUsed);
        registry.Register<BeltBuckle>(BeltBuckleMirrors.AfterPotionUsed);
        registry.Register<ReptileTrinket>(HandleReptileTrinket);
        return registry;
    }

    private static void HandleReptileTrinket(ReptileTrinket relic, AfterPotionUsedMirrorContext context)
    {
        if (context.Potion.Owner == relic.Owner && context.Simulator.IsInProgress)
        {
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<ReptileTrinketPower>(
                owner, relic.DynamicVars.Strength.BaseValue, owner, cardSource: null);
        }
    }
}

internal sealed class AfterPotionUsedMirrorContext : CombatMirrorContext
{
    public required PotionModel Potion { get; init; }

    public required Creature? Target { get; init; }
}
