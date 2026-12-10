using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class OstyCardMirrors
{
    public static void CleanseOnPlay(Cleanse card, CardOnPlayMirrorContext context)
    {
        context.Simulator.SummonOsty(card.Owner, card.DynamicVars.Summon.BaseValue);
        if (context.Simulator.IsEnding || context.State.GetCreature(card.Owner.Creature).IsDead)
        {
            return;
        }

        var cards = context.OwnerState.DrawPile.Cards;
        if (cards is [var onlyCard])
        {
            context.Simulator.Exhaust(onlyCard);
        }
        else if (cards.Count > 1)
        {
            context.History.RecordRisk(PredictionRiskReason.UnresolvedPlayerChoice);
        }
    }

    public static void DirgeOnPlay(Dirge card, CardOnPlayMirrorContext context)
    {
        var count = context.ResolveEnergyXValue();
        for (var i = 0; i < count; i++)
        {
            context.Simulator.SummonOsty(card.Owner, card.DynamicVars.Summon.BaseValue);
        }

        context.Simulator.CreateAndAddGeneratedCardsToCombat<Soul>(
            card.Owner,
            PileType.Draw,
            count,
            card.Owner,
            CardPilePosition.Random,
            upgrade: card.IsUpgraded);
    }

    public static void LegionOfBoneOnPlay(LegionOfBone card, CardOnPlayMirrorContext context)
    {
        var targets = context.State.PlayerCreatures
            .Where(creature => context.State.GetCreature(creature).IsAlive)
            .ToArray();

        foreach (var target in targets)
        {
            context.Simulator.SummonOsty(target.Player!, card.DynamicVars.Summon.BaseValue);
        }
    }

    public static void SacrificeOnPlay(Sacrifice card, CardOnPlayMirrorContext context)
    {
        if (context.State.GetOsty(card.Owner) is not { IsAlive: true } osty)
        {
            return;
        }

        var vars = card.DynamicVars;
        var block = vars.CalculationBase.BaseValue + vars.CalculationExtra.BaseValue * (3m * osty.MaxHp);
        context.Simulator.Kill(osty.Creature, cardSource: context.Card);
        context.GainBlock(card.Owner.Creature, block, vars.CalculatedBlock.Props);
    }

    public static void SpurOnPlay(Spur card, CardOnPlayMirrorContext context)
    {
        context.Simulator.SummonOsty(card.Owner, card.DynamicVars.Summon.BaseValue);
        if (context.State.GetOsty(card.Owner) is { } osty)
        {
            context.Simulator.Heal(osty.Creature, card.DynamicVars.Heal.BaseValue);
        }
    }
}
