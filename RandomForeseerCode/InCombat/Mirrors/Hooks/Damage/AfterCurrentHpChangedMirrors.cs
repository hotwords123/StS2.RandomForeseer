using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common.Mirrors;
using Models = MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Damage;

using Registry = MethodMirrorRegistry<AbstractModel, AfterCurrentHpChangedMirrorContext>;

internal static class AfterCurrentHpChangedMirrors
{
    private static readonly MirrorMethodSpec AfterCurrentHpChanged = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterCurrentHpChanged),
        [typeof(Creature), typeof(decimal)]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterCurrentHpChangedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterCurrentHpChanged);

        registry.RegisterIgnored<Crusher>();
        registry.RegisterIgnored<Rocket>();
        registry.Register<RedSkull>(HandleRedSkull);
        registry.Register<NecroMasteryPower>(HandleNecroMasteryPower);
        // MeatOnTheBone's status feeds room-end healing. Wuppy persists HP on the relic,
        // while subsequent damage redirects already read the pet's simulated HP.
        registry.RegisterIgnored<MeatOnTheBone>();
        registry.RegisterIgnored<Models.Relics.Wuppy>();

        return registry;
    }

    private static void HandleRedSkull(RedSkull relic, AfterCurrentHpChangedMirrorContext context)
    {
        if (!context.Simulator.IsInProgress)
        {
            return;
        }

        var ownerState = context.State.GetCreature(relic.Owner.Creature);
        var threshold = ownerState.MaxHp * (relic.DynamicVars[RedSkull._hpThresholdKey].BaseValue / 100m);
        var shouldApplyStrength = ownerState.CurrentHp <= threshold;
        var state = context.StateStore.Get(relic, () => new FlagPredictionState(relic._strengthApplied));
        if (shouldApplyStrength != state.Value)
        {
            var amount = relic.DynamicVars.Strength.BaseValue;
            context.Simulator.ApplyPower<StrengthPower>(
                relic.Owner.Creature,
                shouldApplyStrength ? amount : -amount,
                relic.Owner.Creature,
                null);
            state.Value = shouldApplyStrength;
        }
    }

    private static void HandleNecroMasteryPower(NecroMasteryPower power, AfterCurrentHpChangedMirrorContext context)
    {
        if (context.Delta < 0m &&
            context.Creature.Monster is Osty &&
            context.Creature.PetOwner == power.Owner.Player)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                -context.Delta * context.State.GetPowerAmount(power),
                ValueProp.Unblockable | ValueProp.Unpowered,
                power.Owner);
        }
    }
}

internal sealed class AfterCurrentHpChangedMirrorContext : CombatMirrorContext
{
    public required Creature Creature { get; init; }

    public required decimal Delta { get; init; }
}
