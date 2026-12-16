using MegaCrit.Sts2.Core.Entities.FoolArrows;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Arrow;

using Registry = MethodMirrorRegistry<AbstractModel, ImpaledArrowMirrorContext>;

/// <summary>See <see cref="Hook.AfterArrowDislodged"/>.</summary>
internal static class AfterArrowDislodgedMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, ImpaledArrowMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterArrowDislodged),
            [typeof(ImpaledPower), typeof(ArrowSlot), typeof(PlayerChoiceContext), typeof(CardModel)]));
        registry.Register<EpicRetrieval>(HandleEpicRetrieval);
        registry.Register<Twine>(HandleTwine);
        registry.Register<YahPower>(HandleYahPower);
        return registry;
    }

    private static void HandleEpicRetrieval(EpicRetrieval card, ImpaledArrowMirrorContext context)
    {
        if (context.Power.Applier == card.Owner.Creature && context.Source?.References(card) == true)
        {
            context.Simulator.GainEnergy(card.Owner, context.Source.Preview.DynamicVars.Energy.BaseValue);
        }
    }

    private static void HandleTwine(Twine relic, ImpaledArrowMirrorContext context)
    {
        if (context.Arrow.Owner == relic.Owner)
        {
            context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
        }
    }

    private static void HandleYahPower(YahPower power, ImpaledArrowMirrorContext context)
    {
        if (context.Arrow.Owner.Creature == power.Owner)
        {
            context.Simulator.GainEnergy(context.Arrow.Owner, context.State.GetPowerAmount(power));
        }
    }
}
