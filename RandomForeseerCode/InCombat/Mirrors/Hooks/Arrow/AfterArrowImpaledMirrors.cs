using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

using Registry = MethodMirrorRegistry<AbstractModel, ImpaledArrowMirrorContext>;

/// <summary>See <see cref="Hook.AfterArrowImpaled"/>.</summary>
internal static class AfterArrowImpaledMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, ImpaledArrowMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterArrowImpaled),
            [typeof(ImpaledPower), typeof(ArrowSlot), typeof(PlayerChoiceContext), typeof(CardModel)]));
        registry.Register<ExplosiveArrowsPower>(HandleExplosiveArrowsPower);
        return registry;
    }

    private static void HandleExplosiveArrowsPower(ExplosiveArrowsPower power, ImpaledArrowMirrorContext context)
    {
        var arrows = ImpaledPowerMirrors.GetArrows(context.Power, context.Simulator);
        if (arrows.FirstOrDefault()?.Owner.Creature == power.Owner)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }
}
