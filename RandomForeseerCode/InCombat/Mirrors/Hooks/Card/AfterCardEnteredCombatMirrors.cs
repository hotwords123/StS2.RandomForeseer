using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Card;

using Registry = MethodMirrorRegistry<AbstractModel, AfterCardEnteredCombatMirrorContext>;

/// <summary>Mirrors <see cref="AbstractModel.AfterCardEnteredCombat"/>.</summary>
internal static class AfterCardEnteredCombatMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterCardEnteredCombatMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterCardEnteredCombat),
            [typeof(CardModel)]));

        registry.Register<BansheesCry>(HandleBansheesCry);
        registry.Register<Flatten>(HandleFlatten);
        registry.Register<Midnight>(HandleMidnight);
        registry.Register<Pinpoint>((card, context) => ReduceCostForFinishedPlays(card, context, CardType.Skill));
        registry.Register<Stomp>((card, context) => ReduceCostForFinishedPlays(card, context, CardType.Attack));

        registry.Register<GalvanicPower>(HandleGalvanicPower);
        registry.Register<HexPower>(HandleHexPower);
        registry.Register<RingingPower>(HandleRingingPower);
        registry.Register<SmoggyPower>(HandleSmoggyPower);
        registry.Register<TangledPower>(HandleTangledPower);
        registry.Register<VitalSparkPower>(HandleVitalSparkPower);
        registry.Register<Hexed>(HandleHexed);
        registry.Register<GhostSeed>(HandleGhostSeed);
        registry.Register<SwordSagePower>(HandleSwordSagePower);

        return registry;
    }

    private static void HandleBansheesCry(BansheesCry card, AfterCardEnteredCombatMirrorContext context)
    {
        if (card != context.OriginalCard || context.PreviewCard.IsClone)
        {
            return;
        }

        var owner = context.PreviewCard.Owner;
        var count = CombatManager.Instance.History.CardPlaysFinished.Count(entry =>
            entry.WasEthereal && entry.CardPlay.Player == owner);
        count += context.History.OfType<CombatPredictionCardPlayFinishedEntry>().Count(entry =>
            entry.WasEthereal && entry.CardPlay.Player == owner);
        context.MutablePreviewCard.EnergyCost.AddThisCombat(-count * context.PreviewCard.DynamicVars.Energy.IntValue);
    }

    private static void HandleFlatten(Flatten card, AfterCardEnteredCombatMirrorContext context)
    {
        if (card != context.OriginalCard || context.State.GetOsty(context.PreviewCard.Owner) is not { } osty)
        {
            return;
        }

        var attacked = context.History.LiveEntriesThisTurn<CreatureAttackedEntry>()
            .Any(entry => entry.Actor == osty.Creature) ||
            context.History.EntriesThisTurn<CombatPredictionCreatureAttackedEntry>()
                .Any(entry => entry.Attacker == osty.Creature);
        if (attacked)
        {
            context.MutablePreviewCard.EnergyCost.SetThisTurn(0);
        }
    }

    private static void HandleMidnight(Midnight card, AfterCardEnteredCombatMirrorContext context)
    {
        if (card != context.OriginalCard || context.PreviewCard.IsClone)
        {
            return;
        }

        var count = CombatManager.Instance.History.Entries.OfType<CardExhaustedEntry>().Count() +
                    context.History.Count<CombatPredictionCardExhaustedEntry>();
        context.MutablePreviewCard.EnergyCost.AddThisCombat(-count);
    }

    private static void ReduceCostForFinishedPlays(
        CardModel card,
        AfterCardEnteredCombatMirrorContext context,
        CardType type)
    {
        if (card != context.OriginalCard || context.PreviewCard.IsClone)
        {
            return;
        }

        var count = context.History.CardPlaysFinishedThisTurn.Count(play =>
            play.Player == context.PreviewCard.Owner && play.Card.Type == type);
        context.MutablePreviewCard.EnergyCost.AddThisTurn(-count);
    }

    private static void HandleGalvanicPower(GalvanicPower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard is { Affliction: null, Type: CardType.Power })
        {
            context.Simulator.Afflict<Galvanized>(context.Card, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleHexPower(HexPower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player && context.PreviewCard.Affliction == null)
        {
            context.Simulator.Afflict<Hexed>(context.Card, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleRingingPower(RingingPower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player && context.PreviewCard.Affliction == null)
        {
            context.Simulator.Afflict<Ringing>(context.Card, 1m);
        }
    }

    private static void HandleSmoggyPower(SmoggyPower power, AfterCardEnteredCombatMirrorContext context)
    {
        var card = context.PreviewCard;
        if (card.Owner != power.Owner.Player || card.Affliction != null || card.Type != CardType.Skill)
        {
            return;
        }

        if (context.History.CardPlaysStartedThisTurn.Any(play =>
                play.Player == card.Owner && play.Card.Type == CardType.Skill))
        {
            context.Simulator.Afflict<Smog>(context.Card, 1m);
        }
    }

    private static void HandleTangledPower(TangledPower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player &&
            context.PreviewCard is { Affliction: null, Type: CardType.Attack })
        {
            context.Simulator.Afflict<Entangled>(context.Card, 1m);
        }
    }

    private static void HandleVitalSparkPower(VitalSparkPower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard is { Affliction: null, Type: CardType.Skill })
        {
            context.Simulator.Afflict<Tainted>(context.Card, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleHexed(Hexed affliction, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.Card.References(affliction.Card) &&
            !context.State.HasPower<HexPower>(context.PreviewCard.Owner.Creature))
        {
            context.Simulator.ClearAffliction(context.Card);
        }
    }

    private static void HandleGhostSeed(GhostSeed relic, AfterCardEnteredCombatMirrorContext context)
    {
        var card = context.PreviewCard;
        if (card.Owner == relic.Owner && GhostSeed.CanAffect(card))
        {
            context.MutablePreviewCard.AddKeyword(CardKeyword.Ethereal);
        }
    }

    private static void HandleSwordSagePower(SwordSagePower power, AfterCardEnteredCombatMirrorContext context)
    {
        if (context.PreviewCard is SovereignBlade { IsClone: false } blade && blade.Owner == power.Owner.Player)
        {
            context.MutablePreviewCard.BaseReplayCount += context.State.GetPowerAmount(power);
        }
    }
}

internal sealed class AfterCardEnteredCombatMirrorContext : CombatCardMirrorContext;
