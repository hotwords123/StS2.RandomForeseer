using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Card;

using Registry = MethodMirrorRegistry<AbstractModel, AfterCardGeneratedForCombatMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.AfterCardGeneratedForCombat.
internal static class AfterCardGeneratedForCombatMirrors
{
    private static readonly MirrorMethodSpec AfterCardGeneratedForCombat = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterCardGeneratedForCombat),
        [typeof(CardModel), typeof(Player)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterCardGeneratedForCombatMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterCardGeneratedForCombat);

        registry.Register<Aeonglass>(HandleAeonglass);
        registry.Register<ArsenalPower>(HandleArsenalPower);
        registry.Register<AllIsWellPower>(HandleAllIsWellPower);
        registry.Register<Fertilizer>(HandleFertilizer);
        registry.Register<Regalite>(HandleRegalite);
        registry.Register<SoulboundPower>(HandleSoulboundPower);
        registry.Register<PillarOfCreationPower>(HandlePillarOfCreationPower);
        registry.Register<SmokestackPower>(HandleSmokestackPower);
        registry.Register<TrashToTreasurePower>(HandleTrashToTreasurePower);
        registry.Register<RocketPunch>(HandleRocketPunch);

        return registry;
    }

    private static void HandleAeonglass(Aeonglass monster, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.MutablePreviewCard is Wither wither)
        {
            for (var i = 0; i < monster.WitherUpgradeCount; i++)
            {
                wither.FakeUpgrade();
            }
        }
    }

    private static void HandleArsenalPower(ArsenalPower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator?.Creature == power.Owner)
        {
            context.Simulator.ApplyPower<StrengthPower>(
                power.Owner,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleFertilizer(Fertilizer relic, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator == relic.Owner && context.PreviewCard is Sadness)
        {
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<StrengthPower>(owner, relic.DynamicVars.Strength.BaseValue, owner, null);
        }
    }

    private static void HandleRegalite(Regalite relic, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator != relic.Owner)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new RegalitePredictionState(relic));
        if (state.UsedThisTurn)
        {
            return;
        }

        state.UsedThisTurn = true;
        context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
    }

    private static void HandleAllIsWellPower(AllIsWellPower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator?.Creature == power.Owner && context.PreviewCard is Sadness)
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleSoulboundPower(SoulboundPower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator?.Creature != power.Applier ||
            context.PreviewCard is not Soul ||
            power.Owner.Player is not { } player)
        {
            return;
        }

        var state = context.StateStore.Get<SoulboundPredictionState>(power);
        if (state.IsAddingSoul)
        {
            return;
        }

        state.IsAddingSoul = true;
        try
        {
            context.Simulator.CreateAndAddGeneratedCardsToCombat<Soul>(
                player,
                PileType.Draw,
                context.State.GetPowerAmount(power),
                player,
                CardPilePosition.Random);
        }
        finally
        {
            state.IsAddingSoul = false;
        }
    }

    private static void HandlePillarOfCreationPower(PillarOfCreationPower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator?.Creature == power.Owner)
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleSmokestackPower(SmokestackPower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.PreviewCard.Type == CardType.Status &&
            context.Creator?.Creature == power.Owner)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleTrashToTreasurePower(TrashToTreasurePower power, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.PreviewCard.Type != CardType.Status ||
            context.Creator?.Creature != power.Owner ||
            power.Owner.Player is not { } player)
        {
            return;
        }

        for (var i = 0; i < context.State.GetPowerAmount(power); i++)
        {
            context.Simulator.OrbChannelRandom(player);
        }
    }

    private static void HandleRocketPunch(RocketPunch card, AfterCardGeneratedForCombatMirrorContext context)
    {
        if (context.Creator == card.Owner &&
            context.PreviewCard.Owner == card.Owner &&
            context.PreviewCard.Type == CardType.Status)
        {
            context.State.FindCard(card)?.MutablePreview.EnergyCost.AddUntilPlayed(-1);
        }
    }
}

internal sealed class AfterCardGeneratedForCombatMirrorContext : CombatCardMirrorContext
{
    public required Player? Creator { get; init; }
}

internal sealed class SoulboundPredictionState
{
    public bool IsAddingSoul { get; set; }
}

internal sealed class RegalitePredictionState(Regalite relic)
{
    public bool UsedThisTurn { get; set; } = relic._usedThisTurn;
}
