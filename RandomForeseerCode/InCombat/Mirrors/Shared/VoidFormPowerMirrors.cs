using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Hooks;
using RandomForeseer.InCombat.Mirrors.Hooks.Card;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

/// <summary>Mirrors <see cref="VoidFormPower"/>.</summary>
internal static class VoidFormPowerMirrors
{
    public static void BeforeApplied(VoidFormPower power, PowerAppliedMirrorContext context)
    {
        HideTemporaryZeroCostVisual(power, context.StateStore);
    }

    public static void BeforePowerAmountChanged(VoidFormPower power, PowerAmountChangedMirrorContext context)
    {
        if (context.Power == power)
        {
            HideTemporaryZeroCostVisual(power, context.StateStore);
        }
    }

    public static decimal TryModifyEnergyCostInCombatLate(
        VoidFormPower power,
        ModifyEnergyCostInCombatMirrorContext context) =>
        ShouldSkip(power, context.Card, context) ? context.Cost : 0;

    public static decimal TryModifyStarCost(VoidFormPower power, ModifyStarCostMirrorContext context) =>
        ShouldSkip(power, context.Card, context) ? context.Cost : 0;

    public static void AfterCardPlayed(VoidFormPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature == power.Owner &&
            context.CardPlay is { IsAutoPlay: false, IsLastInSeries: true })
        {
            CardsPlayedThisTurn(power, context.StateStore).Value++;
        }
    }

    private static bool ShouldSkip(VoidFormPower power, PredictedCard card, CombatMirrorContext context) =>
        card.Preview.Owner.Creature != power.Owner ||
        card.GetPile(context.State)?.Type is not (PileType.Hand or PileType.Play) ||
        CardsPlayedThisTurn(power, context.StateStore).Value >= context.State.GetPowerAmount(power);

    private static void HideTemporaryZeroCostVisual(VoidFormPower power, PredictionStateStore store)
    {
        // Simpleton compares costs at turn end using this same counter.
        CardsPlayedThisTurn(power, store).Value = Really.bigNumber;
    }

    private static CounterPredictionState CardsPlayedThisTurn(VoidFormPower power, PredictionStateStore store) =>
        store.Get(
            power,
            () => new CounterPredictionState(power.GetInternalData<VoidFormPower.Data>().cardsPlayedThisTurn));
}
