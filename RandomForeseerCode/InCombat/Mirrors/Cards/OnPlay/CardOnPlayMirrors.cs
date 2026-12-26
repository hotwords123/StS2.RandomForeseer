using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

using Registry = MethodMirrorRegistry<CardModel, CardOnPlayMirrorContext>;

// Simulation-facing facade and central registration index for mirrored CardModel.OnPlay behavior.
internal static class CardOnPlayMirrors
{
    private static readonly MirrorMethodSpec OnPlay = new(
        typeof(CardModel),
        "OnPlay",
        ReflectionFlags.NonPublicInstance,
        [typeof(PlayerChoiceContext), typeof(CardPlay)]);

    private static readonly Registry Registry = CreateRegistry();

    public static bool AllowInference
    {
        get => Registry.AllowInference;
        set => Registry.AllowInference = value;
    }

    public static void InvalidateLookupCache()
    {
        Registry.InvalidateLookupCache();
    }

    public static bool CanMirror(CardModel card)
    {
        return Registry.HasRegisteredHandler(card);
    }

    public static bool IsOnPlayInvocation(PredictionInvocation invocation)
    {
        return ReferenceEquals(invocation.Method, OnPlay.BaseMethod);
    }

    public static MirrorDispatchResult Invoke(
        CombatPredictionSimulator simulator,
        PredictedCard card,
        CardPlay cardPlay)
    {
        // The mutable preview is the receiver because OnPlay handlers may mutate the played card.
        // CardOnPlayMirrorContext maps its source back to the original card and exposes that same
        // original model as the StateStore key.
        return Registry.Invoke(card.MutablePreview, new()
        {
            Simulator = simulator,
            Card = card,
            CardPlay = cardPlay
        });
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(OnPlay);

        registry.Register<HowlFromBeyond>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<IAmInvincible>(GeneralCardMirrors.GeneralBlockOnPlay);
        registry.Register<Havoc>(AutoPlayCardMirrors.HavocOnPlay);
        registry.Register<Cascade>(AutoPlayCardMirrors.CascadeOnPlay);
        registry.Register<Eidolon>(AutoPlayCardMirrors.EidolonOnPlay);
        registry.Register<KnifeTrap>(AutoPlayCardMirrors.KnifeTrapOnPlay);

        registry.Register<Alchemize>(MiscCardMirrors.AlchemizeOnPlay);
        registry.Register<MadScience>(MiscCardMirrors.MadScienceOnPlay);
        registry.Register<SecondWind>(MiscCardMirrors.SecondWindOnPlay);
        registry.Register<ShadowStep>(MiscCardMirrors.ShadowStepOnPlay);
        registry.Register<StormOfSteel>(MiscCardMirrors.StormOfSteelOnPlay);

        registry.Register<BelieveInYou>(EnergyCardMirrors.BelieveInYouOnPlay);
        registry.Register<DoubleEnergy>(EnergyCardMirrors.DoubleEnergyOnPlay);
        registry.Register<EnergySurge>(EnergyCardMirrors.EnergySurgeOnPlay);
        registry.Register<ForgottenRitual>(EnergyCardMirrors.ForgottenRitualOnPlay);
        registry.Register<Sunder>(EnergyCardMirrors.SunderOnPlay);

        registry.Register<Cleanse>(OstyCardMirrors.CleanseOnPlay);
        registry.Register<Dirge>(OstyCardMirrors.DirgeOnPlay);
        registry.Register<LegionOfBone>(OstyCardMirrors.LegionOfBoneOnPlay);
        registry.Register<Sacrifice>(OstyCardMirrors.SacrificeOnPlay);
        registry.Register<Spur>(OstyCardMirrors.SpurOnPlay);

        registry.Register<ChoFirm>(BlockCardMirrors.ChoFirmOnPlay);
        registry.Register<ChoLimbs>(BlockCardMirrors.ChoLimbsOnPlay);
        registry.Register<DeathsDoor>(BlockCardMirrors.DeathsDoorOnPlay);
        registry.Register<EvilEye>(BlockCardMirrors.EvilEyeOnPlay);
        registry.Register<HarmonicShield>(BlockCardMirrors.HarmonicShieldOnPlay);
        registry.Register<Intercept>(BlockCardMirrors.InterceptOnPlay);
        registry.Register<Mimic>(BlockCardMirrors.MimicOnPlay);

        registry.Register<BlightStrike>(PowerApplicationCardMirrors.BlightStrikeOnPlay);
        registry.Register<BouncingFlask>(PowerApplicationCardMirrors.BouncingFlaskOnPlay);
        registry.Register<Brace>(PowerApplicationCardMirrors.BraceOnPlay);
        registry.Register<BubbleBubble>(PowerApplicationCardMirrors.BubbleBubbleOnPlay);
        registry.Register<CrushUnder>(PowerApplicationCardMirrors.CrushUnderOnPlay);
        registry.Register<Dominate>(PowerApplicationCardMirrors.DominateOnPlay);
        registry.Register<DyingStar>(PowerApplicationCardMirrors.DyingStarOnPlay);
        registry.Register<EndOfDays>(PowerApplicationCardMirrors.EndOfDaysOnPlay);
        registry.Register<Expose>(PowerApplicationCardMirrors.ExposeOnPlay);
        registry.Register<GoForTheEyes>(PowerApplicationCardMirrors.GoForTheEyesOnPlay);
        registry.Register<Hang>(PowerApplicationCardMirrors.HangOnPlay);
        registry.Register<HighFive>(PowerApplicationCardMirrors.HighFiveOnPlay);
        registry.Register<KiRest>(PowerApplicationCardMirrors.KiRestOnPlay);
        registry.Register<Malaise>(PowerApplicationCardMirrors.MalaiseOnPlay);
        registry.Register<Misery>(PowerApplicationCardMirrors.MiseryOnPlay);
        registry.Register<MoltenFist>(PowerApplicationCardMirrors.MoltenFistOnPlay);
        registry.Register<Nail>(PowerApplicationCardMirrors.NailOnPlay);
        registry.Register<NegativePulse>(PowerApplicationCardMirrors.NegativePulseOnPlay);
        registry.Register<NoEscape>(PowerApplicationCardMirrors.NoEscapeOnPlay);
        registry.Register<Outbreak>(PowerApplicationCardMirrors.OutbreakOnPlay);
        registry.Register<PiercingWail>(PowerApplicationCardMirrors.PiercingWailOnPlay);
        registry.Register<Resonance>(PowerApplicationCardMirrors.ResonanceOnPlay);
        registry.Register<Shockwave>(PowerApplicationCardMirrors.ShockwaveOnPlay);
        registry.Register<ShowOff>(PowerApplicationCardMirrors.ShowOffOnPlay);
        registry.Register<Synchronize>(PowerApplicationCardMirrors.SynchronizeOnPlay);
        registry.Register<TheBomb>(PowerApplicationCardMirrors.TheBombOnPlay);
        registry.Register<TheHangedMan>(PowerApplicationCardMirrors.TheHangedManOnPlay);

        registry.Register<BurningPact>(CardDrawCardMirrors.BurningPactOnPlay);
        registry.Register<CalculatedGamble>(CardDrawCardMirrors.CalculatedGambleOnPlay);
        registry.Register<CompileDriver>(CardDrawCardMirrors.CompileDriverOnPlay);
        registry.Register<Constellation>(CardDrawCardMirrors.ConstellationOnPlay);
        registry.Register<EscapePlan>(CardDrawCardMirrors.EscapePlanOnPlay);
        registry.Register<Fetch>(CardDrawCardMirrors.FetchOnPlay);
        registry.Register<Ftl>(CardDrawCardMirrors.FtlOnPlay);
        registry.Register<HuddleUp>(CardDrawCardMirrors.HuddleUpOnPlay);
        registry.Register<Impatience>(CardDrawCardMirrors.ImpatienceOnPlay);
        registry.Register<KiHop>(CardDrawCardMirrors.KiHopOnPlay);
        registry.Register<Optimism>(CardDrawCardMirrors.OptimismOnPlay);
        registry.Register<Pillage>(CardDrawCardMirrors.PillageOnPlay);
        registry.Register<Reboot>(CardDrawCardMirrors.RebootOnPlay);
        registry.Register<Restlessness>(CardDrawCardMirrors.RestlessnessOnPlay);
        registry.Register<Scrape>(CardDrawCardMirrors.ScrapeOnPlay);
        registry.Register<Scrawl>(CardDrawCardMirrors.ScrawlOnPlay);
        registry.Register<SteadyCadence>(CardDrawCardMirrors.SteadyCadenceOnPlay);
        registry.Register<WheelOfFortune>(CardDrawCardMirrors.WheelOfFortuneOnPlay);

        registry.Register<FlakCannon>(RandomTargetAttackCardMirrors.FlakCannonOnPlay);
        registry.Register<Ricochet>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<RipAndTear>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Stardust>(RandomTargetAttackCardMirrors.StardustOnPlay);
        registry.Register<SweepingGaze>(RandomTargetAttackCardMirrors.SweepingGazeOnPlay);
        registry.Register<SwordBoomerang>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Volley>(RandomTargetAttackCardMirrors.VolleyOnPlay);

        registry.Register<AstralPulse>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Barrage>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<DaggerSpray>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Dismantle>(MultiHitAttackCardMirrors.DismantleOnPlay);
        registry.Register<EpicRetrieval>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<FiendFire>(MultiHitAttackCardMirrors.FiendFireOnPlay);
        registry.Register<Finisher>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Flechettes>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<GunkUp>(MultiHitAttackCardMirrors.GunkUpOnPlay);
        registry.Register<HeavenlyDrill>(MultiHitAttackCardMirrors.HeavenlyDrillOnPlay);
        registry.Register<HelixDrill>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<LunarBlast>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Maul>(MultiHitAttackCardMirrors.MaulOnPlay);
        registry.Register<PullFromBelow>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Radiate>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Rattle>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<RhythmStrike>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<SovereignBlade>(MultiHitAttackCardMirrors.SovereignBladeOnPlay);
        registry.Register<Spite>(MultiHitAttackCardMirrors.SpiteOnPlay);
        registry.Register<TearAsunder>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<TwinStrike>(GeneralCardMirrors.GeneralAttackOnPlay);

        registry.Register<BlossomShot>(ArrowCardMirrors.BlossomShotOnPlay);
        registry.Register<BowSmack>(ArrowCardMirrors.BowSmackOnPlay);
        registry.Register<DivineShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<FoolishShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<HeavyShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<HobblingShot>(ArrowCardMirrors.HobblingShotOnPlay);
        registry.Register<MelodicShot>(ArrowCardMirrors.MelodicShotOnPlay);
        registry.Register<QuickShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<Quiver>(ArrowCardMirrors.QuiverOnPlay);
        registry.Register<RainShot>(ArrowCardMirrors.RainShotOnPlay);
        registry.Register<Recall>(ArrowCardMirrors.RecallOnPlay);
        registry.Register<RepeatShot>(ArrowCardMirrors.RepeatShotOnPlay);
        registry.Register<SkyShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<TheShot>(ArrowCardMirrors.GeneralShotOnPlay);
        registry.Register<TrickShot>(ArrowCardMirrors.TrickShotOnPlay);
        registry.Register<TwinShot>(ArrowCardMirrors.TwinShotOnPlay);
        registry.Register<Uproot>(ArrowCardMirrors.UprootOnPlay);
        registry.Register<Wrest>(ArrowCardMirrors.WrestOnPlay);

        registry.Register<BoneShards>(SpecialAttackCardMirrors.BoneShardsOnPlay);
        registry.Register<Claw>(SpecialAttackCardMirrors.ClawOnPlay);
        registry.Register<GoldAxe>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<EchoingSlash>(SpecialAttackCardMirrors.EchoingSlashOnPlay);
        registry.Register<Fisticuffs>(SpecialAttackCardMirrors.FisticuffsOnPlay);
        registry.Register<KnockoutBlow>(SpecialAttackCardMirrors.KnockoutBlowOnPlay);
        registry.Register<MementoMori>(SpecialAttackCardMirrors.MementoMoriOnPlay);
        registry.Register<Omnislice>(SpecialAttackCardMirrors.OmnisliceOnPlay);
        registry.Register<PactsEnd>(SpecialAttackCardMirrors.PactsEndOnPlay);
        registry.Register<Rampage>(SpecialAttackCardMirrors.RampageOnPlay);
        registry.Register<SculptingStrike>(SpecialAttackCardMirrors.SculptingStrikeOnPlay);
        registry.Register<Shiv>(SpecialAttackCardMirrors.ShivOnPlay);
        registry.Register<TheBall>(SpecialAttackCardMirrors.TheBallOnPlay);
        registry.Register<TheScythe>(SpecialAttackCardMirrors.TheScytheOnPlay);
        registry.Register<Timber>(SpecialAttackCardMirrors.TimberOnPlay);
        registry.Register<WahBlast>(SpecialAttackCardMirrors.WahBlastOnPlay);
        registry.Register<WahHammer>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<WahSymphony>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<Whistle>(SpecialAttackCardMirrors.WhistleOnPlay);

        registry.Register<BallLightning>(OrbCardMirrors.BallLightningOnPlay);
        registry.Register<BulkUp>(OrbCardMirrors.BulkUpOnPlay);
        registry.Register<Capacitor>(OrbCardMirrors.CapacitorOnPlay);
        registry.Register<Chaos>(OrbCardMirrors.ChaosOnPlay);
        registry.Register<TheMagician>(OrbCardMirrors.TheMagicianOnPlay);
        registry.Register<Chill>(OrbCardMirrors.ChillOnPlay);
        registry.Register<ColdSnap>(OrbCardMirrors.ColdSnapOnPlay);
        registry.Register<ConsumingShadow>(OrbCardMirrors.ConsumingShadowOnPlay);
        registry.Register<Coolheaded>(OrbCardMirrors.CoolheadedOnPlay);
        registry.Register<Darkness>(OrbCardMirrors.DarknessOnPlay);
        registry.Register<Dualcast>(OrbCardMirrors.DualcastOnPlay);
        registry.Register<Fusion>(OrbCardMirrors.FusionOnPlay);
        registry.Register<Glacier>(OrbCardMirrors.GlacierOnPlay);
        registry.Register<Glasswork>(OrbCardMirrors.GlassworkOnPlay);
        registry.Register<Hibernate>(OrbCardMirrors.HibernateOnPlay);
        registry.Register<IceLance>(OrbCardMirrors.IceLanceOnPlay);
        registry.Register<Ignition>(OrbCardMirrors.IgnitionOnPlay);
        registry.Register<MeteorStrike>(OrbCardMirrors.MeteorStrikeOnPlay);
        registry.Register<Modded>(OrbCardMirrors.ModdedOnPlay);
        registry.Register<MultiCast>(OrbCardMirrors.MultiCastOnPlay);
        registry.Register<Null>(OrbCardMirrors.NullOnPlay);
        registry.Register<Quadcast>(OrbCardMirrors.QuadcastOnPlay);
        registry.Register<Rainbow>(OrbCardMirrors.RainbowOnPlay);
        registry.Register<Refract>(OrbCardMirrors.RefractOnPlay);
        registry.Register<ShadowShield>(OrbCardMirrors.ShadowShieldOnPlay);
        registry.Register<Shatter>(OrbCardMirrors.ShatterOnPlay);
        registry.Register<Spinner>(OrbCardMirrors.SpinnerOnPlay);
        registry.Register<Tempest>(OrbCardMirrors.TempestOnPlay);
        registry.Register<TeslaCoil>(OrbCardMirrors.TeslaCoilOnPlay);
        registry.Register<Voltaic>(OrbCardMirrors.VoltaicOnPlay);
        registry.Register<Zap>(OrbCardMirrors.ZapOnPlay);

        registry.Register<Anointed>(CardSelectionCardMirrors.AnointedOnPlay);
        registry.Register<BeatDown>(CardSelectionCardMirrors.BeatDownOnPlay);
        registry.Register<Catastrophe>(CardSelectionCardMirrors.CatastropheOnPlay);
        registry.Register<Cinder>(CardSelectionCardMirrors.CinderOnPlay);
        registry.Register<ChoChorus>(CardSelectionCardMirrors.ChoChorusOnPlay);
        registry.Register<DrainPower>(CardSelectionCardMirrors.DrainPowerOnPlay);
        registry.Register<HiddenGem>(CardSelectionCardMirrors.HiddenGemOnPlay);
        registry.Register<KiChant>(CardSelectionCardMirrors.KiChantOnPlay);
        registry.Register<SeekerStrike>(CardSelectionCardMirrors.SeekerStrikeOnPlay);
        registry.Register<TheFool>(CardSelectionCardMirrors.TheFoolOnPlay);
        registry.Register<TheDevil>(CardSelectionCardMirrors.TheDevilOnPlay);
        registry.Register<TheWorld>(CardSelectionCardMirrors.TheWorldOnPlay);
        registry.Register<TheHermit>(CardSelectionCardMirrors.TheHermitOnPlay);
        registry.Register<Thrash>(CardSelectionCardMirrors.ThrashOnPlay);
        registry.Register<TrueGrit>(CardSelectionCardMirrors.TrueGritOnPlay);
        registry.Register<Uproar>(CardSelectionCardMirrors.UproarOnPlay);

        registry.Register<Abundance>(CardGenerationCardMirrors.AbundanceOnPlay);
        registry.Register<BundleOfJoy>(CardGenerationCardMirrors.BundleOfJoyOnPlay);
        registry.Register<BlotOutTheSky>(CardGenerationCardMirrors.BlotOutTheSkyOnPlay);
        registry.Register<CaptureSpirit>(CardGenerationCardMirrors.CaptureSpiritOnPlay);
        registry.Register<Distraction>(CardGenerationCardMirrors.DistractionOnPlay);
        registry.Register<Discovery>(CardGenerationCardMirrors.DiscoveryOnPlay);
        registry.Register<InfernalBlade>(CardGenerationCardMirrors.InfernalBladeOnPlay);
        registry.Register<JackOfAllTrades>(CardGenerationCardMirrors.JackOfAllTradesOnPlay);
        registry.Register<Jackpot>(CardGenerationCardMirrors.JackpotOnPlay);
        registry.Register<Largesse>(CardGenerationCardMirrors.LargesseOnPlay);
        registry.Register<ManifestAuthority>(CardGenerationCardMirrors.ManifestAuthorityOnPlay);
        registry.Register<Metamorphosis>(CardGenerationCardMirrors.MetamorphosisOnPlay);
        registry.Register<Quasar>(CardGenerationCardMirrors.QuasarOnPlay);
        registry.Register<Splash>(CardGenerationCardMirrors.SplashOnPlay);
        registry.Register<Stoke>(CardGenerationCardMirrors.StokeOnPlay);
        registry.Register<TheHierophant>(CardGenerationCardMirrors.TheHierophantOnPlay);
        registry.Register<TheLovers>(CardGenerationCardMirrors.TheLoversOnPlay);
        registry.Register<TheSun>(CardGenerationCardMirrors.TheSunOnPlay);
        registry.Register<WhiteNoise>(CardGenerationCardMirrors.WhiteNoiseOnPlay);

        registry.Register<StrikeIronclad>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<StrikeSilent>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<StrikeRegent>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<StrikeNecrobinder>(GeneralCardMirrors.GeneralAttackOnPlay);
        registry.Register<StrikeDefect>(GeneralCardMirrors.GeneralAttackOnPlay);

        registry.Register<DefendIronclad>(GeneralCardMirrors.GeneralBlockOnPlay);
        registry.Register<DefendSilent>(GeneralCardMirrors.GeneralBlockOnPlay);
        registry.Register<DefendRegent>(GeneralCardMirrors.GeneralBlockOnPlay);
        registry.Register<DefendNecrobinder>(GeneralCardMirrors.GeneralBlockOnPlay);
        registry.Register<DefendDefect>(GeneralCardMirrors.GeneralBlockOnPlay);

        registry.RegisterInferrer(CardOnPlayInferrer.Infer);

        return registry;
    }
}
