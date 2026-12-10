using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Achievements;
using MegaCrit.Sts2.Core.Models.Afflictions;
using MegaCrit.Sts2.Core.Models.Badges;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Mirrors.Hooks.Power;
using RandomForeseer.InCombat.Mirrors.Shared;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Card;

using Registry = MethodMirrorRegistry<AbstractModel, AfterCardPlayedMirrorContext>;

// Mirrors the prediction-relevant parts of Hook.AfterCardPlayed and its late phase.
internal static class AfterCardPlayedMirrors
{
    private static readonly MirrorMethodSpec AfterCardPlayed = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterCardPlayed),
        [typeof(PlayerChoiceContext), typeof(CardPlay)]);

    private static readonly MirrorMethodSpec AfterCardPlayedLate = MirrorMethodSpec.Hook(
        nameof(AbstractModel.AfterCardPlayedLate),
        [typeof(PlayerChoiceContext), typeof(CardPlay)]);

    private static readonly Registry Registry = CreateRegistry();
    private static readonly Registry LateRegistry = CreateLateRegistry();

    public static void Invoke(AbstractModel listener, AfterCardPlayedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    public static void InvokeLate(AbstractModel listener, AfterCardPlayedMirrorContext context)
    {
        LateRegistry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(AfterCardPlayed);

        registry.RegisterIgnored<Play20CardsSingleTurnAchievement>();
        registry.RegisterIgnored<SkillSilent1Achievement>();

        registry.RegisterIgnored<CccComboModel>();

        registry.Register<BansheesCry>(HandleBansheesCry);
        registry.Register<Pinpoint>(HandlePinpoint);

        registry.Register<Glam>(HandleGlam);
        registry.Register<Goopy>(HandleGoopy);
        registry.Register<Sown>(HandleSown);
        registry.Register<Swift>(HandleSwift);
        registry.Register<Vigorous>(HandleVigorous);

        registry.Register<AfterimagePower>(HandleAfterimagePower);
        registry.Register<BlackHolePower>(HandleBlackHolePower);
        registry.Register<CalamityPower>(HandleCalamityPower);
        registry.Register<CurlUpPower>(HandleCurlUpPower);
        registry.Register<DevourLifePower>(HandleDevourLifePower);
        registry.RegisterIgnored<EchoFormPower>();
        registry.Register<EnragePower>(HandleEnragePower);
        registry.Register<EncorePower>(HandleEncorePower);
        registry.Register<EnsemblePower>(HandleEnsemblePower);
        registry.Register<GalvanicPower>(HandleGalvanicPower);
        registry.Register<GravityPower>(HandleGravityPower);
        registry.Register<HauntPower>(HandleHauntPower);
        registry.Register<ImitationLearningPower>(HandleImitationLearningPower);
        registry.Register<JugglingPower>(HandleJugglingPower);
        registry.Register<LostLutePower>(HandleLostLutePower);
        registry.Register<LullabyPower>(HandleLullabyPower);
        registry.Register<MasterPlannerPower>(HandleMasterPlannerPower);
        registry.Register<MonologuePower>(HandleMonologuePower);
        registry.Register<MotifPower>(HandleMotifPower);
        registry.Register<OblivionPower>(HandleOblivionPower);
        registry.RegisterIgnored<PaleBlueDotPower>();
        registry.Register<PanachePower>(HandlePanachePower);
        registry.Register<RagePower>(HandleRagePower);
        registry.Register<RupturePower>(HandleRupturePower);
        registry.Register<SerpentFormPower>(HandleSerpentFormPower);
        registry.Register<SlowPower>(HandleSlowPower);
        registry.Register<SongPathPower>(HandleSongPathPower);
        registry.Register<SmoggyPower>(HandleSmoggyPower);
        registry.Register<SneakyPower>(HandleSneakyPower);
        registry.Register<StormPower>(HandleStormPower);
        registry.Register<StretchPower>(HandleStretchPower);
        registry.Register<StranglePower>(HandleStranglePower);
        registry.Register<SubroutinePower>(HandleSubroutinePower);
        registry.Register<TenderPower>(HandleTenderPower);
        registry.Register<TunePower>(HandleTunePower);
        registry.Register<VitalSparkPower>(HandleVitalSparkPower);
        registry.Register<VoidFormPower>(HandleVoidFormPower);
        registry.Register<ViolentChordPower>(HandleViolentChordPower);
        registry.Register<WitheringPresencePower>(HandleWitheringPresencePower);

        registry.RegisterIgnored<ArtOfWar>();
        registry.Register<BrilliantScarf>(HandleBrilliantScarf);
        registry.Register<ConductorsBaton>(HandleConductorsBaton);
        registry.Register<DaughterOfTheWind>(HandleDaughterOfTheWind);
        registry.Register<GamePiece>(HandleGamePiece);
        registry.Register<HelicalDart>(HandleHelicalDart);
        registry.Register<IronClub>(HandleIronClub);
        registry.Register<IvoryTile>(HandleIvoryTile);
        registry.Register<Kunai>(HandleKunai);
        registry.Register<Kusarigama>(HandleKusarigama);
        registry.Register<LetterOpener>(HandleLetterOpener);
        registry.Register<LostWisp>(HandleLostWisp);
        registry.Register<MummifiedHand>(HandleMummifiedHand);
        registry.Register<MusicBox>(HandleMusicBox);
        registry.Register<Nunchaku>(HandleNunchaku);
        registry.Register<OrnamentalFan>(HandleOrnamentalFan);
        registry.Register<PaelsLegion>(HandlePaelsLegion);
        registry.Register<PenNib>(HandlePenNib);
        registry.Register<Permafrost>(HandlePermafrost);
        registry.RegisterIgnored<Pocketwatch>();
        registry.Register<RainbowRing>(HandleRainbowRing);
        registry.Register<RazorTooth>(HandleRazorTooth);
        registry.RegisterIgnored<RippleBasin>();
        registry.Register<Shuriken>(HandleShuriken);
        registry.Register<TuningFork>(HandleTuningFork);
        registry.Register<UnsettlingLamp>(UnsettlingLampMirrors.AfterCardPlayed);
        registry.Register<Vambrace>(HandleVambrace);
        registry.RegisterIgnored<VelvetChoker>();

        return registry;
    }

    private static Registry CreateLateRegistry()
    {
        var registry = new Registry(AfterCardPlayedLate);

        registry.Register<MakeItSo>(HandleMakeItSo);
        registry.Register<RightHandHand>(HandleRightHandHand);

        return registry;
    }

    private static void HandleEncorePower(EncorePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature == power.Owner)
        {
            var state = context.StateStore.Get(power, () => new EncorePredictionState(power));
            if (state.CardsBeingPlayed.Remove(context.Card.Original))
            {
                state.CardsPlayed++;
            }
        }
    }

    private static void HandleEnsemblePower(EnsemblePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.CardPlay.Player.Creature != power.Owner && context.CardPlay.IsLastInSeries)
        {
            context.Simulator.DecrementPower(power);
        }
    }

    private static void HandleLullabyPower(LullabyPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature != power.Owner || !context.Simulator.IsInProgress)
        {
            return;
        }

        var state = context.StateStore.Get(power, () => new FlagPredictionState(power._proccdThisTurn));
        if (state.Value || MelodyMirrors.MelodiesThisTurn(context.Simulator, context.PreviewCard.Owner) != 3)
        {
            return;
        }

        state.Value = true;
        context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
    }

    private static void HandleSongPathPower(SongPathPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player &&
            context.PreviewCard.Tags.Contains(CardTag.Cho) &&
            MelodyMirrors.IsFirstPlayThisTurn(context.Simulator, context.CardPlay, CardTag.Cho))
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleViolentChordPower(ViolentChordPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player &&
            context.PreviewCard.Tags.Contains(CardTag.Wah) &&
            MelodyMirrors.IsFirstPlayThisTurn(context.Simulator, context.CardPlay, CardTag.Wah))
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleTunePower(TunePower power, AfterCardPlayedMirrorContext context)
    {
        var owner = context.PreviewCard.Owner;
        var amount = context.State.GetPowerAmount(power);
        if (amount <= 0 || owner != power.Owner.Player ||
            !context.PreviewCard.Tags.Contains(CardTag.Ki) ||
            !MelodyMirrors.IsFirstPlayThisTurn(context.Simulator, context.CardPlay, CardTag.Ki))
        {
            return;
        }

        var selected = context.State.GetPlayerCombatState(owner).Hand.Cards
            .Where(card => card.Preview.IsUpgradable)
            .TakeRandom(amount, context.Rng.CombatCardSelection);
        List<PredictedCard> upgraded = [];
        foreach (var card in selected)
        {
            if (context.Simulator.Upgrade(card))
            {
                upgraded.Add(card);
            }
        }

        if (upgraded.Count > 0)
        {
            context.History.CardsSelected(upgraded);
        }
    }

    private static void HandleStretchPower(StretchPower power, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get<StretchPredictionState>(power);
        if (state.Play != context.CardPlay)
        {
            return;
        }

        state.Play = null;
        if (state.GaveBonus)
        {
            state.GaveBonus = false;
            context.Simulator.ModifyPowerAmount(power, -state.StartingAmount, null, null);
        }
    }

    private static void HandleMotifPower(MotifPower power, AfterCardPlayedMirrorContext context)
    {
        var count = CountFirstMelodies(power, context);
        if (count > 0)
        {
            context.Simulator.Draw(context.PreviewCard.Owner, count * context.State.GetPowerAmount(power));
        }
    }

    private static void HandleLostLutePower(LostLutePower power, AfterCardPlayedMirrorContext context)
    {
        var count = CountFirstMelodies(power, context);
        if (count > 0)
        {
            context.Simulator.AutoPlayFromDrawPile(
                context.PreviewCard.Owner,
                count * context.State.GetPowerAmount(power),
                CardPilePosition.Top);
        }
    }

    private static int CountFirstMelodies(PowerModel power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != power.Owner.Player)
        {
            return 0;
        }

        // These listeners use a started-play count of one, rather than MelodyCmd.IsFirstPlayThisTurn.
        return context.PreviewCard.Tags.Count(tag =>
            tag is CardTag.Wah or CardTag.Cho or CardTag.Ki &&
            MelodyMirrors.CountStartedThisTurn(context.Simulator, context.PreviewCard.Owner, tag) == 1);
    }

    private static void HandleDaughterOfTheWind(DaughterOfTheWind relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner && context.PreviewCard.Type == CardType.Attack)
        {
            context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
        }
    }

    private static void HandleBrilliantScarf(BrilliantScarf relic, AfterCardPlayedMirrorContext context)
    {
        if (!context.CardPlay.IsAutoPlay && context.PreviewCard.Owner == relic.Owner)
        {
            var state = context.StateStore.Get(relic, () => new CounterPredictionState(relic._cardsPlayedThisTurn));
            state.Value++;
        }
    }

    private static void HandleGamePiece(GamePiece relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner && context.PreviewCard.Type == CardType.Power)
        {
            context.Simulator.Draw(relic.Owner, relic.DynamicVars.Cards.BaseValue);
        }
    }

    private static void HandleHelicalDart(HelicalDart relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner && context.PreviewCard.Tags.Contains(CardTag.Shiv))
        {
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<HelicalDartPower>(owner, relic.DynamicVars.Dexterity.IntValue, owner, null);
        }
    }

    private static void HandleIronClub(IronClub relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new CounterPredictionState(relic.CardsPlayed));
        if (++state.Value % relic.DynamicVars.Cards.IntValue == 0)
        {
            context.Simulator.Draw(relic.Owner, 1);
        }
    }

    private static void HandleIvoryTile(IvoryTile relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner &&
            context.CardPlay.Resources.EnergyValue >= relic.DynamicVars[IvoryTile._energyThresholdKey].IntValue)
        {
            context.Simulator.GainEnergy(relic.Owner, relic.DynamicVars.Energy.BaseValue);
        }
    }

    private static void HandleKusarigama(Kusarigama relic, AfterCardPlayedMirrorContext context)
    {
        if (!IncrementCounter(relic, relic._attacksPlayedThisTurn, CardType.Attack, context))
        {
            return;
        }

        var target = context.Simulator.SelectRandomTarget(context.State.HittableEnemies);
        if (target is not null)
        {
            context.Simulator.Damage(target, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void HandleLetterOpener(LetterOpener relic, AfterCardPlayedMirrorContext context)
    {
        if (IncrementCounter(relic, relic._skillsPlayedThisTurn, CardType.Skill, context))
        {
            context.Simulator.Damage(context.State.HittableEnemies, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void HandleKunai(Kunai relic, AfterCardPlayedMirrorContext context)
    {
        if (IncrementCounter(relic, relic._attacksPlayedThisTurn, CardType.Attack, context))
        {
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<DexterityPower>(owner, relic.DynamicVars.Dexterity.BaseValue, owner, null);
        }
    }

    private static void HandleLostWisp(LostWisp relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner && context.PreviewCard.Type == CardType.Power)
        {
            context.Simulator.Damage(context.State.HittableEnemies, relic.DynamicVars.Damage, relic.Owner.Creature);
        }
    }

    private static void HandleMummifiedHand(MummifiedHand relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner || context.PreviewCard.Type != CardType.Power)
        {
            return;
        }

        var playerState = context.State.GetPlayerCombatState(relic.Owner);
        var handCards = playerState.Hand.Cards;
        var naturallyCostly = handCards
            .Where(card => card.Preview.EnergyCost._base > 0 || card.Preview.BaseStarCost > 0)
            .ToList();
        var rng = context.Rng.CombatCardSelection;
        var selectedCard = rng.NextItem(naturallyCostly.Where(card => card.CostsEnergyOrStars(context.Simulator)))
            ?? rng.NextItem(handCards.Where(card => card.CostsEnergyOrStars(context.Simulator)))
            ?? rng.NextItem(naturallyCostly)
            ?? rng.NextItem(handCards);
        if (selectedCard is not null)
        {
            selectedCard.SetToFreeThisTurn();
            context.Simulator.History.CardsSelected([selectedCard]);
        }
    }

    private static void HandleMusicBox(MusicBox relic, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(relic, () => new MusicBoxPredictionState(relic));
        if (state.CardBeingPlayed != context.Card.Original)
        {
            return;
        }

        var clone = context.Card.CreateClone(context.State);
        clone.MutablePreview.AddKeyword(CardKeyword.Ethereal);
        context.Simulator.AddGeneratedCardToCombat(
            clone,
            PileType.Hand,
            relic.Owner,
            resultKind: CardGenerationResultKind.Contextual);
        state.WasUsedThisTurn = true;
        state.CardBeingPlayed = null;
    }

    private static void HandleNunchaku(Nunchaku relic, AfterCardPlayedMirrorContext context)
    {
        if (IncrementCounter(relic, relic.AttacksPlayed, CardType.Attack, context))
        {
            context.Simulator.GainEnergy(relic.Owner, relic.DynamicVars.Energy.BaseValue);
        }
    }

    private static void HandleOrnamentalFan(OrnamentalFan relic, AfterCardPlayedMirrorContext context)
    {
        if (IncrementCounter(relic, relic._attacksPlayedThisTurn, CardType.Attack, context))
        {
            context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
        }
    }

    private static void HandlePermafrost(Permafrost relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner || context.PreviewCard.Type != CardType.Power)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new FlagPredictionState(relic._activatedThisCombat));
        if (!state.Value)
        {
            context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
            state.Value = true;
        }
    }

    private static void HandlePaelsLegion(PaelsLegion relic, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(relic, () => new PaelsLegionPredictionState(relic));
        if (state.AffectedCardPlay == context.CardPlay)
        {
            state.AffectedCardPlay = null;
            state.Cooldown = relic.DynamicVars["Turns"].IntValue;
            state.TriggeredBlockLastTurn = true;
        }
    }

    private static void HandlePenNib(PenNib relic, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(relic, () => new PenNibPredictionState(relic));
        if (state.AttackToDouble == context.Card.Original)
        {
            state.AttackToDouble = null;
        }
    }

    private static void HandleRazorTooth(RazorTooth relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == relic.Owner &&
            context.PreviewCard.Type is CardType.Attack or CardType.Skill &&
            context.PreviewCard.IsUpgradable)
        {
            context.Simulator.Upgrade(context.Card);
        }
    }

    private static void HandleRainbowRing(RainbowRing relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new RainbowRingPredictionState(relic));
        if (state.ActivationCountThisTurn >= 1)
        {
            return;
        }

        state.AttacksPlayedThisTurn += context.PreviewCard.Type == CardType.Attack ? 1 : 0;
        state.SkillsPlayedThisTurn += context.PreviewCard.Type == CardType.Skill ? 1 : 0;
        state.PowersPlayedThisTurn += context.PreviewCard.Type == CardType.Power ? 1 : 0;
        if (state.AttacksPlayedThisTurn > 0 && state.SkillsPlayedThisTurn > 0 && state.PowersPlayedThisTurn > 0)
        {
            state.ActivationCountThisTurn++;
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<StrengthPower>(owner, relic.DynamicVars.Strength.BaseValue, owner, null);
            context.Simulator.ApplyPower<DexterityPower>(owner, relic.DynamicVars.Dexterity.BaseValue, owner, null);
        }
    }

    private static void HandleTuningFork(TuningFork relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner || context.PreviewCard.Type != CardType.Skill)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new CounterPredictionState(relic.SkillsPlayed));
        if (++state.Value >= relic.DynamicVars.Cards.IntValue)
        {
            context.Simulator.GainBlock(relic.Owner.Creature, relic.DynamicVars.Block);
            state.Value -= relic.DynamicVars.Cards.IntValue;
        }
    }

    private static void HandleVambrace(Vambrace relic, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(relic, () => new VambracePredictionState(relic));
        if (context.PreviewCard.Owner == relic.Owner &&
            context.Card.Original == state.TriggeringCard &&
            !state.BlockGainedThisCombat)
        {
            state.BlockGainedThisCombat = true;
        }
    }

    private static void HandleConductorsBaton(ConductorsBaton relic, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner || !context.Simulator.IsInProgress)
        {
            return;
        }

        var state = context.StateStore.Get(relic, () => new FlagPredictionState(relic._triggeredThisTurn));
        if (state.Value || MelodyMirrors.MelodiesThisTurn(context.Simulator, relic.Owner) != 3)
        {
            return;
        }

        state.Value = true;
        var owner = relic.Owner.Creature;
        context.Simulator.ApplyPower<ConductorsBatonPower>(owner, 1, owner, null);
    }

    private static void HandleShuriken(Shuriken relic, AfterCardPlayedMirrorContext context)
    {
        if (IncrementCounter(relic, relic._attacksPlayedThisTurn, CardType.Attack, context))
        {
            var owner = relic.Owner.Creature;
            context.Simulator.ApplyPower<StrengthPower>(owner, relic.DynamicVars.Strength.BaseValue, owner, null);
        }
    }

    private static void HandleAfterimagePower(AfterimagePower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount) && amount > 0)
        {
            context.Simulator.GainBlock(power.Owner, amount, ValueProp.Unpowered);
        }
    }

    private static void HandleBlackHolePower(BlackHolePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.CardPlay.Resources.StarsSpent > 0 &&
            context.PreviewCard.Owner == power.Owner.Player &&
            context.CardPlay.IsLastInSeries)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
        }
    }

    private static void HandleCalamityPower(CalamityPower power, AfterCardPlayedMirrorContext context)
    {
        if (!TryTakeCardPlayAmount(power, context, out _) || power.Owner.Player is not { } player)
        {
            return;
        }

        var cards = player.GetUnlockedCharacterCards()
            .Where(card => card.Type == CardType.Attack)
            .GetForCombat(player, context.State.GetPowerAmount(power), context.Rng.CombatCardGeneration)
            .ToList();
        context.Simulator.AddGeneratedCardsToCombat(cards, PileType.Hand, player);
    }

    private static void HandleCurlUpPower(CurlUpPower power, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get<CurlUpPredictionState>(power);
        if (state.PlayedCard != context.Card.Original)
        {
            return;
        }

        state.PlayedCard = null;
        var block = context.State.GetPowerAmount(power);
        context.Simulator.GainBlock(power.Owner, block, ValueProp.Unpowered);
        // LouseProgenitor.Curled only controls the uncurl animation and sound on its next attack.
        context.Simulator.RemovePower(power);
    }

    private static void HandleDevourLifePower(DevourLifePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard is Soul && context.PreviewCard.Owner.Creature == power.Owner)
        {
            context.Simulator.SummonOsty(context.PreviewCard.Owner, context.State.GetPowerAmount(power));
        }
    }

    private static void HandleEnragePower(EnragePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Type == CardType.Skill)
        {
            context.Simulator.ApplyPower<StrengthPower>(
                power.Owner,
                context.State.GetPowerAmount(power),
                power.Owner,
                null);
        }
    }

    private static void HandleGalvanicPower(GalvanicPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Affliction is Galvanized)
        {
            context.Simulator.Damage(
                context.PreviewCard.Owner.Creature,
                context.State.GetPowerAmount(power),
                DamageProps.cardUnpowered,
                dealer: null);
        }
    }

    private static void HandleGravityPower(GravityPower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount) && amount > 0)
        {
            context.Simulator.Damage(context.State.HittableEnemies, amount, ValueProp.Unpowered, power.Owner);
        }
    }

    private static void HandleHauntPower(HauntPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard is Soul && context.PreviewCard.Owner.Creature == power.Owner)
        {
            var target = context.Simulator.SelectRandomTarget(context.State.HittableEnemies);
            if (target is not null)
            {
                context.Simulator.Damage(
                    target,
                    context.State.GetPowerAmount(power),
                    DamageProps.nonCardHpLoss,
                    dealer: null);
            }
        }
    }

    private static void HandleMasterPlannerPower(MasterPlannerPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player && context.PreviewCard.Type == CardType.Skill)
        {
            context.MutablePreviewCard.AddKeyword(CardKeyword.Sly);
        }
    }

    private static void HandleImitationLearningPower(
        ImitationLearningPower power,
        AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get<ImitationLearningPredictionState>(power);
        var index = state.CardAndClones.FindIndex(pair => pair.Card == context.Card);
        if (index < 0)
        {
            return;
        }

        var clone = state.CardAndClones[index].Clone;
        state.CardAndClones.RemoveAt(index);

        if (HookMirrors.ShouldPlay(context.Simulator, clone, out _, AutoPlayType.Default))
        {
            context.Simulator.DecrementPower(power);
        }

        context.Simulator.AutoPlay(clone);
    }

    private static void HandleJugglingPower(JugglingPower power, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(power, () => new JugglingPredictionState(power));
        if (context.Card != state.CardToClone)
        {
            return;
        }

        state.CardToClone = null;
        for (var i = 0; i < context.State.GetPowerAmount(power); i++)
        {
            context.Simulator.AddGeneratedCardToCombat(
                context.Card.CreateClone(context.State),
                PileType.Hand,
                power.Owner.Player,
                resultKind: CardGenerationResultKind.Contextual);
        }
    }

    private static void HandleMonologuePower(MonologuePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player &&
            TryTakeCardPlayAmount(power, context, out var amount))
        {
            context.Simulator.ApplyPower<StrengthPower>(power.Owner, amount, power.Owner, null);

            var state = context.StateStore.Get(power, () => new MonologuePredictionState(power));
            state.StrengthApplied += power.DynamicVars.Strength.IntValue;
        }
    }

    private static void HandleOblivionPower(OblivionPower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount))
        {
            context.Simulator.ApplyPower<DoomPower>(power.Owner, amount, power.Applier, null);
        }
    }

    private static void HandlePanachePower(PanachePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != power.Owner.Player)
        {
            return;
        }

        var state = context.StateStore.Get(power, () => new PanachePredictionState(power));
        if (state.AlreadyApplied && --state.CardsLeft <= 0)
        {
            context.Simulator.Damage(
                context.State.HittableEnemies,
                context.State.GetPowerAmount(power),
                ValueProp.Unpowered,
                power.Owner);
            state.CardsLeft = PanachePower._baseCardsLeft;
        }
        state.AlreadyApplied = true;
    }

    private static void HandleRagePower(RagePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player && context.PreviewCard.Type == CardType.Attack)
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleSerpentFormPower(SerpentFormPower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount) && amount > 0)
        {
            var target = context.Simulator.SelectRandomTarget(context.State.HittableEnemies);
            if (target is not null)
            {
                context.Simulator.Damage(target, amount, ValueProp.Unpowered, power.Owner);
            }
        }
    }

    private static void HandleRupturePower(RupturePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature == power.Owner &&
            context.StateStore.Get<RupturePredictionState>(power).Amounts.Remove(context.Card.Original, out var amount))
        {
            context.Simulator.ApplyPower<StrengthPower>(power.Owner, amount, power.Owner, null);
        }
    }

    private static void HandleSmoggyPower(SmoggyPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature != power.Owner || context.PreviewCard.Type != CardType.Skill)
        {
            return;
        }

        foreach (var card in context.State.GetPlayerCombatState(context.PreviewCard.Owner).AllCards.ToList())
        {
            if (card.Preview.Type == CardType.Skill && card.Preview.Affliction is null)
            {
                context.Simulator.Afflict<Smog>(card, 1);
            }
        }
    }

    private static void HandleSlowPower(SlowPower power, AfterCardPlayedMirrorContext context)
    {
        var state = context.StateStore.Get(
            power,
            () => new CounterPredictionState(power.DynamicVars[SlowPower._slowAmountKey].IntValue));
        state.Value++;
    }

    private static void HandleSneakyPower(SneakyPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature != power.Owner && context.PreviewCard.Type == CardType.Attack)
        {
            context.Simulator.GainBlock(power.Owner, context.State.GetPowerAmount(power), ValueProp.Unpowered);
        }
    }

    private static void HandleStormPower(StormPower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount) && amount > 0 &&
            power.Owner.Player is { } player)
        {
            context.Simulator.OrbChannel<LightningOrb>(player, amount);
        }
    }

    private static void HandleStranglePower(StranglePower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount))
        {
            context.Simulator.Damage(power.Owner, amount, DamageProps.nonCardHpLoss, dealer: null);
        }
    }

    private static void HandleSubroutinePower(SubroutinePower power, AfterCardPlayedMirrorContext context)
    {
        if (TryTakeCardPlayAmount(power, context, out var amount) && amount > 0 && power.Owner.Player is { } player)
        {
            context.Simulator.GainEnergy(player, amount);
        }
    }

    private static void HandleVoidFormPower(VoidFormPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner.Creature == power.Owner &&
            context.CardPlay is { IsAutoPlay: false, IsLastInSeries: true })
        {
            context.StateStore.Get(power, () => new VoidFormPredictionState(power)).CardsPlayedThisTurn++;
        }
    }

    private static void HandleTenderPower(TenderPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == power.Owner.Player)
        {
            var state = context.StateStore.Get(power, () => new TenderPredictionState(power));
            state.CardsPlayedThisTurn++;

            context.Simulator.ApplyPower<StrengthPower>(power.Owner, -1, power.Applier, null);
            context.Simulator.ApplyPower<DexterityPower>(power.Owner, -1, power.Applier, null);
        }
    }

    private static void HandleVitalSparkPower(VitalSparkPower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Affliction is Tainted)
        {
            context.Simulator.ApplyPower<TaintedPower>(
                context.PreviewCard.Owner.Creature,
                context.State.GetPowerAmount(power),
                null,
                null);
        }
    }

    private static void HandleWitheringPresencePower(WitheringPresencePower power, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != power.Target?.Player)
        {
            return;
        }

        var state = context.StateStore.Get(power,
            () => new CounterPredictionState(power.DynamicVars[WitheringPresencePower._cardsLeftKey].IntValue));
        if (--state.Value <= 0)
        {
            context.Simulator.CreateAndAddGeneratedCardsToCombat<Wither>(
                context.PreviewCard.Owner,
                PileType.Hand,
                1,
                creator: null);
            state.Value = WitheringPresencePower._baseCardsLeft;
        }
    }

    private static void HandleBansheesCry(BansheesCry card, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == card.Owner &&
            context.Card.GetKeywords(context.Simulator).Contains(CardKeyword.Ethereal) &&
            context.State.FindCard(card) is { } predictedCard)
        {
            predictedCard.MutablePreview.EnergyCost.AddThisCombat(-card.DynamicVars.Energy.IntValue);
        }
    }

    private static void HandlePinpoint(Pinpoint card, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == card.Owner &&
            context.PreviewCard.Type == CardType.Skill &&
            context.State.FindCard(card) is { } predictedCard)
        {
            predictedCard.MutablePreview.EnergyCost.AddThisTurn(-1);
        }
    }

    private static void HandleGoopy(Goopy enchantment, AfterCardPlayedMirrorContext context)
    {
        if (context.Card.References(enchantment.Card) && context.MutablePreviewCard.Enchantment is Goopy preview)
        {
            preview._amount++;
        }
    }

    private static void HandleGlam(Glam enchantment, AfterCardPlayedMirrorContext context)
    {
        if (context.Card.References(enchantment.Card) && context.MutablePreviewCard.Enchantment is Glam preview)
        {
            preview._status = EnchantmentStatus.Disabled;
        }
    }

    private static void HandleVigorous(Vigorous enchantment, AfterCardPlayedMirrorContext context)
    {
        if (context.Card.References(enchantment.Card) && context.MutablePreviewCard.Enchantment is Vigorous preview)
        {
            preview._status = EnchantmentStatus.Disabled;
        }
    }

    private static void HandleSown(Sown enchantment, AfterCardPlayedMirrorContext context)
    {
        if (context.Card.References(enchantment.Card) && context.MutablePreviewCard.Enchantment is Sown preview)
        {
            preview._status = EnchantmentStatus.Disabled;
        }
    }

    private static void HandleSwift(Swift enchantment, AfterCardPlayedMirrorContext context)
    {
        if (context.Card.References(enchantment.Card) && context.MutablePreviewCard.Enchantment is Swift preview)
        {
            preview._status = EnchantmentStatus.Disabled;
        }
    }

    private static void HandleMakeItSo(MakeItSo card, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != card.Owner ||
            context.PreviewCard.Type != CardType.Skill ||
            context.State.FindCard(card) is not { } predictedCard ||
            predictedCard.GetPile(context.State)?.Type == PileType.Hand)
        {
            return;
        }

        var count = CombatManager.Instance.History.CardPlaysFinished.Count(entry =>
            entry.HappenedThisTurn(context.CombatState) &&
            entry.CardPlay.Card.Type == CardType.Skill &&
            entry.CardPlay.Player == card.Owner);
        count += context.History.OfType<CombatPredictionCardPlayFinishedEntry>().Count(entry =>
            entry.CardPlay.Card.Type == CardType.Skill && entry.CardPlay.Player == card.Owner);
        if (count % card.DynamicVars.Cards.IntValue == 0)
        {
            context.Simulator.AddToPile(predictedCard, PileType.Hand);
        }
    }

    private static void HandleRightHandHand(RightHandHand card, AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner == card.Owner &&
            context.CardPlay.Resources.EnergyValue >= card.DynamicVars.Energy.IntValue &&
            context.State.FindCard(card) is { } predictedCard &&
            predictedCard.GetPile(context.State)?.Type == PileType.Discard)
        {
            context.Simulator.AddToPile(predictedCard, PileType.Hand);
        }
    }

    private static bool IncrementCounter(
        RelicModel relic,
        int initialValue,
        CardType cardType,
        AfterCardPlayedMirrorContext context)
    {
        if (context.PreviewCard.Owner != relic.Owner || context.PreviewCard.Type != cardType)
        {
            return false;
        }

        var state = context.StateStore.Get(relic, () => new CounterPredictionState(initialValue));
        return ++state.Value % relic.DynamicVars.Cards.IntValue == 0;
    }

    private static bool TryTakeCardPlayAmount(
        AbstractModel model,
        AfterCardPlayedMirrorContext context,
        out int amount)
    {
        return context.StateStore.TryTakeCardPlayAmount(model, context.CardPlay, out amount);
    }
}

internal sealed class AfterCardPlayedMirrorContext : CombatCardMirrorContext
{
    public required CardPlay CardPlay { get; init; }
}

internal sealed class PanachePredictionState(PanachePower power)
{
    public bool AlreadyApplied { get; set; } = power.GetInternalData<PanachePower.Data>().alreadyApplied;

    public int CardsLeft { get; set; } = power.DynamicVars["CardsLeft"].IntValue;
}

internal sealed class MonologuePredictionState(MonologuePower power)
{
    public decimal StrengthApplied { get; set; } = power.DynamicVars[MonologuePower.strengthAppliedKey].BaseValue;
}

internal sealed class TenderPredictionState(TenderPower power)
{
    public int CardsPlayedThisTurn { get; set; } = power._cardsPlayedThisTurn;
}

internal sealed class RainbowRingPredictionState(RainbowRing relic)
{
    public int AttacksPlayedThisTurn { get; set; } = relic._attacksPlayedThisTurn;

    public int SkillsPlayedThisTurn { get; set; } = relic._skillsPlayedThisTurn;

    public int PowersPlayedThisTurn { get; set; } = relic._powersPlayedThisTurn;

    public int ActivationCountThisTurn { get; set; } = relic._activationCountThisTurn;
}

internal sealed class CurlUpPredictionState
{
    public CardModel? PlayedCard { get; set; }
}
