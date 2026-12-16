using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class BlockCardMirrors
{
    public static void ChoFirmOnPlay(ChoFirm card, CardOnPlayMirrorContext context)
    {
        var blockGains = ArrowCmd.PlayerHasAnyArrows(card.Owner) ? 2 : 1;
        GainBlockRepeatedly(context, blockGains);
    }

    public static void ChoLimbsOnPlay(ChoLimbs card, CardOnPlayMirrorContext context)
    {
        GainBlockRepeatedly(context, 2);
    }

    public static void DeathsDoorOnPlay(DeathsDoor card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner.Creature;
        var appliedDoom = CombatManager.Instance.History.Entries
            .OfType<PowerReceivedEntry>()
            .Any(entry =>
                entry.HappenedThisTurn(context.CombatState) &&
                entry.Power is DoomPower && entry.Applier == owner);
        appliedDoom |= context.History
            .OfType<CombatPredictionPowerReceivedEntry>()
            .Any(entry => entry.Power is DoomPower && entry.Applier == owner);

        GainBlockRepeatedly(context, appliedDoom ? 1 + card.DynamicVars.Repeat.IntValue : 1);
    }

    public static void EvilEyeOnPlay(EvilEye card, CardOnPlayMirrorContext context)
    {
        var owner = card.Owner.Creature;
        var exhaustedCard = CombatManager.Instance.History.Entries
            .OfType<CardExhaustedEntry>()
            .Any(entry => entry.HappenedThisTurn(context.CombatState) && entry.Actor == owner);
        exhaustedCard |= context.History
            .OfType<CombatPredictionCardExhaustedEntry>()
            .Any(entry => entry.Actor == owner);

        GainBlockRepeatedly(context, exhaustedCard ? 2 : 1);
    }

    public static void HarmonicShieldOnPlay(HarmonicShield card, CardOnPlayMirrorContext context)
    {
        GainBlockRepeatedly(context, (int)context.CalculateMelodyAmount());
    }

    public static void InterceptOnPlay(Intercept card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);
        context.ApplyPower<CoveredPower>(context.Target, 1m);
    }

    public static void MimicOnPlay(Mimic card, CardOnPlayMirrorContext context)
    {
        var vars = card.DynamicVars;
        var targetBlock = context.State.GetCreature(context.Target).Block;
        var block = vars.CalculationBase.BaseValue + vars.CalculationExtra.BaseValue * targetBlock;
        context.GainBlock(card.Owner.Creature, block, vars.CalculatedBlock.Props);
    }

    private static void GainBlockRepeatedly(CardOnPlayMirrorContext context, int count)
    {
        var owner = context.PreviewCard.Owner.Creature;
        for (var i = 0; i < count; i++)
        {
            context.GainBlock(owner);
        }
    }
}
