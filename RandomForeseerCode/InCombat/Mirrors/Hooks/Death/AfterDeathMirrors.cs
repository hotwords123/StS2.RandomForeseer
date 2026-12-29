using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Death;

using Registry = MethodMirrorRegistry<AbstractModel, AfterDeathMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.AfterDeath.
internal static class AfterDeathMirrors
{
    private static readonly MirrorMethodSpec AfterDeath = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterDeath),
        [
            typeof(PlayerChoiceContext),
            typeof(Creature),
            typeof(CardModel),
            typeof(bool),
            typeof(float)
        ]);

    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterDeathMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterDeath);

        // These monster callbacks omit encounter presentation and progression. Revivals such as
        // AdaptablePower and spawns such as InfestedPower still report risk via unregistered powers.
        // They need coordinated updates to hittability, listener membership and combat-end checks.
        registry.RegisterIgnored<Aeonglass>();
        registry.RegisterIgnored<DecimillipedeSegment>();
        registry.RegisterIgnored<KinPriest>();
        registry.RegisterIgnored<LagavulinMatriarch>();
        registry.RegisterIgnored<Queen>();
        registry.RegisterIgnored<SoulFysh>();
        registry.RegisterIgnored<TestSubject>();
        registry.RegisterIgnored<TheInsatiable>();
        registry.RegisterIgnored<Vantom>();
        registry.RegisterIgnored<WaterfallGiant>();

        registry.Register<Melancholy>(HandleMelancholy);

        registry.Register<CompostPower>(HandleCompostPower);
        registry.Register<ConstrictPower>(HandleApplierDeath);
        registry.Register<CoveredPower>(HandleApplierDeath);
        registry.Register<CrabRagePower>(HandleCrabRagePower);
        registry.Register<DampenPower>(HandleDampenPower);
        registry.Register<ExplosivePower>(HandleExplosivePower);
        registry.Register<GuardedPower>(HandleApplierDeath);
        registry.Register<HexPower>(HandleApplierDeath);
        registry.Register<ImpaledPower>(ImpaledPowerMirrors.AfterDeath);
        registry.Register<MagicBombPower>(HandleApplierDeath);
        registry.Register<PossessSpeedPower>(PossessPowerMirrors.AfterDeath);
        registry.Register<PossessStrengthPower>(PossessPowerMirrors.AfterDeath);
        registry.Register<RavenousPower>(HandleRavenousPower);
        registry.Register<ShowOffPower>(ShowOffPowerMirrors.AfterDeath);
        registry.Register<ShrinkPower>(HandleShrinkPower);
        registry.Register<SurroundedPower>(SurroundedPowerMirrors.AfterDeath);

        registry.Register<GremlinHorn>(HandleGremlinHorn);

        return registry;
    }

    private static void HandleApplierDeath(PowerModel power, AfterDeathMirrorContext context)
    {
        if (!context.WasRemovalPrevented && context.Creature == power.Applier)
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static void HandleDampenPower(DampenPower power, AfterDeathMirrorContext context)
    {
        if (context.WasRemovalPrevented)
        {
            return;
        }

        var casters = context.StateStore.Get(
            power,
            () => new HashSet<Creature>(power.GetInternalData<DampenPower.Data>().casters));
        if (casters.Remove(context.Creature) && casters.Count == 0)
        {
            context.Simulator.RemovePower(power);
        }
    }

    private static void HandleShrinkPower(ShrinkPower power, AfterDeathMirrorContext context)
    {
        if (!context.Creature.IsPlayer)
        {
            HandleApplierDeath(power, context);
        }
    }

    private static void HandleExplosivePower(ExplosivePower power, AfterDeathMirrorContext context)
    {
        if (context.Creature == power.Owner && !context.WasRemovalPrevented)
        {
            var targets = context.State.PlayerCreatures
                .Where(creature => context.State.GetCreature(creature).IsAlive)
                .ToList();
            context.Simulator.Damage(
                targets,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered | ValueProp.SkipHurtAnim,
                dealer: null);
        }
    }

    private static void HandleCrabRagePower(CrabRagePower power, AfterDeathMirrorContext context)
    {
        if (context.Creature == power.Owner || context.Creature.Side != power.Owner.Side)
        {
            return;
        }

        // Vanilla does not check WasRemovalPrevented before granting Strength and block.
        context.Simulator.ApplyPower<StrengthPower>(
            power.Owner,
            power.DynamicVars.Strength.IntValue,
            power.Owner,
            null);
        context.Simulator.GainBlock(power.Owner, power.DynamicVars.Block);
        context.Simulator.RemovePower(power);
    }

    private static void HandleGremlinHorn(GremlinHorn relic, AfterDeathMirrorContext context)
    {
        if (context.Creature.Side != relic.Owner.Creature.Side)
        {
            context.Simulator.GainEnergy(relic.Owner, relic.DynamicVars.Energy.BaseValue);
            context.Simulator.Draw(relic.Owner, relic.DynamicVars.Cards.BaseValue);
        }
    }

    private static void HandleCompostPower(CompostPower power, AfterDeathMirrorContext context)
    {
        if (context.WasRemovalPrevented)
        {
            return;
        }

        foreach (var teammate in context.State.GetLivingPlayerTeammates(power.Owner, includeSelf: true))
        {
            context.Simulator.GainEnergy(teammate.Player!, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleMelancholy(Melancholy card, AfterDeathMirrorContext context)
    {
        if (!context.WasRemovalPrevented)
        {
            var previewCard = context.State.FindCard(card)?.MutablePreview;
            previewCard?.EnergyCost.AddThisCombat(-previewCard.DynamicVars.Energy.IntValue);
        }
    }

    private static void HandleRavenousPower(RavenousPower power, AfterDeathMirrorContext context)
    {
        if (!context.WasRemovalPrevented &&
            context.Creature != power.Owner &&
            context.Creature.Side == power.Owner.Side &&
            context.State.GetCreature(power.Owner).IsAlive)
        {
            context.Simulator.Stun(power.Owner);
            context.Simulator.ApplyPower<StrengthPower>(
                power.Owner,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }
}

internal sealed class AfterDeathMirrorContext : CombatMirrorContext
{
    public required Creature Creature { get; init; }

    public PredictedCard? Source { get; init; }

    public required bool WasRemovalPrevented { get; init; }
}
