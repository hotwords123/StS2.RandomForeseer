using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

/// <summary>See <see cref="Hook.AfterArrowImpaled"/>.</summary>
internal static class AfterArrowImpaledMirrors
{
    private static readonly MethodMirrorRegistry<AbstractModel, ImpaledArrowMirrorContext> Registry = new(
        MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterArrowImpaled),
            [typeof(ImpaledPower), typeof(ArrowSlot), typeof(PlayerChoiceContext), typeof(CardModel)]));

    public static void Invoke(AbstractModel listener, ImpaledArrowMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }
}
