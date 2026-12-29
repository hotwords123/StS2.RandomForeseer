using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

using Registry = MethodMirrorRegistry<PotionModel, PotionOnUseMirrorContext>;

/// <summary>Owns exact-runtime-type dispatch for mirrored <see cref="PotionModel.OnUse"/> behavior.</summary>
internal static class PotionOnUseMirrors
{
    private static readonly MirrorMethodSpec OnUse = new(
        typeof(PotionModel),
        "OnUse",
        ReflectionFlags.NonPublicInstance,
        [typeof(PlayerChoiceContext), typeof(Creature)]);

    private static readonly Registry Registry = CreateRegistry();

    public static bool AllowInference
    {
        get => Registry.AllowInference;
        set => Registry.AllowInference = value;
    }

    /// <summary>
    /// Returns whether the potion has an explicit or inferred handler without opening a trace or recording risk.
    /// </summary>
    public static bool CanMirror(PotionModel potion)
    {
        return Registry.HasExecutableHandler(potion);
    }

    public static bool IsOnUseInvocation(PredictionInvocation invocation)
    {
        return ReferenceEquals(invocation.Method, OnUse.BaseMethod);
    }

    /// <summary>Invokes the resolved handler inside a potion <see cref="PotionModel.OnUse"/> method frame.</summary>
    /// <remarks>
    /// Unsupported gameplay overrides record <see cref="PredictionRiskReason.MethodNotMirrored"/> risk through the
    /// supplied simulator.
    /// </remarks>
    public static MirrorDispatchResult Invoke(
        CombatPredictionSimulator simulator,
        PotionModel potion,
        Creature? target)
    {
        return Registry.Invoke(potion, new PotionOnUseMirrorContext
        {
            Simulator = simulator,
            Potion = potion,
            Target = target
        });
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(OnUse);

        registry.Register<AttackPotion>(CardGenerationPotionMirrors.OnUse);
        registry.Register<SkillPotion>(CardGenerationPotionMirrors.OnUse);
        registry.Register<PowerPotion>(CardGenerationPotionMirrors.OnUse);
        registry.Register<ColorlessPotion>(CardGenerationPotionMirrors.OnUse);
        registry.Register<CosmicConcoction>(CardGenerationPotionMirrors.OnUse);
        registry.Register<OrobicAcid>(CardGenerationPotionMirrors.OnUse);
        registry.Register<BottledSong>(CardGenerationPotionMirrors.OnUse);

        registry.Register<FirePotion>(DamagePotionMirrors.DamageSelectedTarget);
        registry.Register<PotionShapedRock>(DamagePotionMirrors.DamageSelectedTarget);
        registry.Register<ExplosiveAmpoule>(DamagePotionMirrors.ExplosiveAmpouleOnUse);
        registry.Register<FoulPotion>(DamagePotionMirrors.FoulPotionOnUse);

        registry.Register<BlockPotion>(BlockPotionMirrors.BlockPotionOnUse);
        registry.Register<Fortifier>(BlockPotionMirrors.FortifierOnUse);
        registry.Register<ShipInABottle>(BlockPotionMirrors.ShipInABottleOnUse);

        registry.Register<BottledPotential>(DrawPotionMirrors.BottledPotentialOnUse);
        registry.Register<Clarity>(DrawPotionMirrors.ClarityOnUse);
        registry.Register<CureAll>(DrawPotionMirrors.CureAllOnUse);
        registry.Register<GlowwaterPotion>(DrawPotionMirrors.GlowwaterPotionOnUse);
        registry.Register<SneckoOil>(DrawPotionMirrors.SneckoOilOnUse);
        registry.Register<SwiftPotion>(DrawPotionMirrors.SwiftPotionOnUse);

        registry.Register<BoneBrew>(MiscPotionMirrors.BoneBrewOnUse);
        registry.Register<DistilledChaos>(MiscPotionMirrors.DistilledChaosOnUse);
        registry.Register<EntropicBrew>(MiscPotionMirrors.EntropicBrewOnUse);
        registry.Register<EssenceOfDarkness>(MiscPotionMirrors.EssenceOfDarknessOnUse);
        registry.Register<FairyInABottle>(MiscPotionMirrors.FairyInABottleOnUse);
        registry.Register<RadiantTincture>(MiscPotionMirrors.RadiantTinctureOnUse);
        registry.Register<StarPotion>(MiscPotionMirrors.StarPotionOnUse);

        registry.RegisterInferrer(PotionOnUseInferrer.Infer);

        return registry;
    }
}
