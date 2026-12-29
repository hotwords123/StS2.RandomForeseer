using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Achievements;
using MegaCrit.Sts2.Core.Models.Badges;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Power;

using Registry = MethodMirrorRegistry<AbstractModel, PowerAmountChangedMirrorContext>;
using AfterRegistry = MethodMirrorRegistry<AbstractModel, AfterModifyingPowerAmountMirrorContext>;

/// <summary>
/// Mirrors prediction-relevant commits from the action Hook stages surrounding a power amount change.
/// </summary>
internal static class PowerAmountChangedMirrors
{
    private static readonly MirrorMethodSpec BeforePowerAmountChanged = MirrorMethodSpec.Hook(
        nameof(AbstractModel.BeforePowerAmountChanged),
        [typeof(PowerModel), typeof(decimal), typeof(Creature), typeof(Creature), typeof(CardModel)]);

    private static readonly MirrorMethodSpec AfterPowerAmountChanged = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterPowerAmountChanged),
        [typeof(PlayerChoiceContext), typeof(PowerModel), typeof(decimal), typeof(Creature), typeof(CardModel)]);

    private static readonly MirrorMethodSpec AfterModifyingGiven = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterModifyingPowerAmountGiven),
        [typeof(PowerModel)]);

    private static readonly MirrorMethodSpec AfterModifyingReceived = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterModifyingPowerAmountReceived),
        [typeof(PowerModel)]);

    private static readonly Registry BeforeRegistry = CreateBeforeRegistry();
    private static readonly Registry AfterRegistry = CreateAfterRegistry();
    private static readonly AfterRegistry AfterGivenRegistry = CreateAfterGivenRegistry();
    private static readonly AfterRegistry AfterReceivedRegistry = CreateAfterReceivedRegistry();

    public static void InvokeBefore(AbstractModel listener, PowerAmountChangedMirrorContext context)
    {
        BeforeRegistry.Invoke(listener, context);
    }

    public static void InvokeAfter(AbstractModel listener, PowerAmountChangedMirrorContext context)
    {
        AfterRegistry.Invoke(listener, context);
    }

    public static void InvokeAfterGiven(AbstractModel listener, AfterModifyingPowerAmountMirrorContext context)
    {
        AfterGivenRegistry.Invoke(listener, context);
    }

    public static void InvokeAfterReceived(AbstractModel listener, AfterModifyingPowerAmountMirrorContext context)
    {
        AfterReceivedRegistry.Invoke(listener, context);
    }

    private static Registry CreateBeforeRegistry()
    {
        var registry = new Registry(BeforePowerAmountChanged);
        registry.Register<UnsettlingLamp>(UnsettlingLampMirrors.BeforePowerAmountChanged);
        registry.Register<VoidFormPower>(VoidFormPowerMirrors.BeforePowerAmountChanged);
        return registry;
    }

    private static Registry CreateAfterRegistry()
    {
        var registry = new Registry(AfterPowerAmountChanged);
        registry.RegisterIgnored<SkillNecrobinder1Achievement>();
        registry.RegisterIgnored<SkillNecrobinder2Achievement>();
        registry.RegisterIgnored<SkillSilent2Achievement>();
        registry.RegisterIgnored<DebufferModel>();

        registry.Register<TemporaryStrengthPower>(TemporaryPowerMirrors.AfterPowerAmountChanged);
        registry.Register<TemporaryDexterityPower>(TemporaryPowerMirrors.AfterPowerAmountChanged);
        registry.Register<TemporaryFocusPower>(TemporaryPowerMirrors.AfterPowerAmountChanged);
        registry.Register<TemporaryThornsPower>(TemporaryPowerMirrors.AfterPowerAmountChanged);
        registry.Register<PossessSpeedPower>(PossessPowerMirrors.AfterPowerAmountChanged);
        registry.Register<PossessStrengthPower>(PossessPowerMirrors.AfterPowerAmountChanged);
        registry.Register<ViciousPower>(HandleVicious);
        registry.Register<ShroudPower>(HandleShroud);
        registry.Register<SleightOfFleshPower>(HandleSleightOfFlesh);
        registry.Register<SwordSagePower>(HandleSwordSage);
        // Stacks gained during enemy actions affect damage on the next enemy turn.
        registry.RegisterIgnored<VitalSparkPower>();
        // Sandpit only updates creature positions and encounter audio when its amount changes.
        registry.RegisterIgnored<SandpitPower>();
        return registry;
    }

    private static AfterRegistry CreateAfterGivenRegistry()
    {
        var registry = new AfterRegistry(AfterModifyingGiven);
        registry.RegisterIgnored<SneckoSkull>();
        return registry;
    }

    private static AfterRegistry CreateAfterReceivedRegistry()
    {
        var registry = new AfterRegistry(AfterModifyingReceived);
        registry.Register<ArtifactPower>(HandleArtifactConsumed);
        registry.Register<RuinedHelmet>(HandleRuinedHelmetConsumed);
        return registry;
    }

    private static void HandleVicious(ViciousPower vicious, PowerAmountChangedMirrorContext context)
    {
        if (context.Amount > 0m &&
            context.Applier == vicious.Owner &&
            context.Power is VulnerablePower &&
            vicious.Owner.Player is { } player)
        {
            context.Simulator.Draw(player, context.State.GetPowerAmount(vicious));
        }
    }

    private static void HandleShroud(ShroudPower shroud, PowerAmountChangedMirrorContext context)
    {
        if (context.Applier == shroud.Owner && context.Power is DoomPower)
        {
            context.Simulator.GainBlock(shroud.Owner, context.State.GetPowerAmount(shroud), ValueProp.Unpowered);
        }
    }

    private static void HandleSleightOfFlesh(SleightOfFleshPower sleightOfFlesh, PowerAmountChangedMirrorContext context)
    {
        if (context.Amount != 0m &&
            context.Power.GetTypeForAmount(context.Amount) == PowerType.Debuff &&
            context.Target.IsEnemy &&
            context.Applier == sleightOfFlesh.Owner &&
            context.Power is not ITemporaryPower)
        {
            context.Simulator.Damage(
                context.Target,
                context.State.GetPowerAmount(sleightOfFlesh),
                ValueProp.Unpowered,
                sleightOfFlesh.Owner);
        }
    }

    private static void HandleSwordSage(SwordSagePower swordSage, PowerAmountChangedMirrorContext context)
    {
        if (context.Power is not SwordSagePower ||
            context.Power.Owner != swordSage.Owner ||
            swordSage.Owner.Player is not { PlayerCombatState: not null } player)
        {
            return;
        }

        var amount = (int)context.Amount;
        foreach (var card in context.State.GetPlayerCombatState(player).AllCards)
        {
            if (card.Preview is SovereignBlade blade && blade.Owner == player)
            {
                card.MutablePreview.BaseReplayCount += amount;
            }
        }
    }

    private static void HandleArtifactConsumed(
        ArtifactPower artifact,
        AfterModifyingPowerAmountMirrorContext context)
    {
        context.Simulator.DecrementPower(artifact);
    }

    private static void HandleRuinedHelmetConsumed(
        RuinedHelmet relic,
        AfterModifyingPowerAmountMirrorContext context)
    {
        var state = context.StateStore.Get(relic, () => new FlagPredictionState(relic._usedThisCombat));
        state.Value = true;
    }
}

internal sealed class PowerAmountChangedMirrorContext : CombatMirrorContext
{
    public required PowerModel Power { get; init; }

    public required decimal Amount { get; init; }

    public required Creature Target { get; init; }

    public required Creature? Applier { get; init; }

    public required PredictedCard? CardSource { get; init; }
}

internal sealed class AfterModifyingPowerAmountMirrorContext : CombatMirrorContext
{
    public required PowerModel Power { get; init; }
}
