using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Potions;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Events;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeEventOptionPrediction
{
    private static readonly RuntimeEventPredictionRegistry Registry = CreateRegistry();

    public static IEnumerable<Type> RegisteredTypes => Registry.RegisteredTypes;

    public static bool TryPredict(
        EventModel source,
        EventOption option,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        // Options with an explicit relic still use the independent pickup preview.
        if (option.Relic != null || !Registry.TryResolve(source, option.TextKey, out var handler))
        {
            tips = null;
            return false;
        }

        return RunPrediction.TryWithRuntime(
            source.Owner!.RunState,
            "event_option_prediction",
            option.TextKey,
            context =>
            {
                var eventModel = context.CopyEvent(source);
                var copiedOption = context.CopyEventOption(option);
                using (context.BeginAction(eventModel, PredictionActionKind.EventOption))
                {
                    handler(context, eventModel, copiedOption);
                }

                var visible = context.RunHistory.GetVisibleHistory(ModData.Settings.FairModeEnabled);
                return Project(eventModel, copiedOption, visible);
            },
            out tips);
    }

    private static IReadOnlyList<IHoverTip> Project(
        EventModel eventModel,
        EventOption option,
        IEnumerable<RunPredictionHistoryEntry> entries)
    {
        var tips = RunPredictionProjector.Project(
            entries.Where(entry => ShouldShowEffect(entry, eventModel.Owner!)),
            rootRelic: option.Relic);

        // Both pages show Mad Science. Replace the type preview with the two candidates,
        // or the chosen rider with its modified grant, only when the replacement is visible.
        if (eventModel is TinkerTime && tips.Any(tip => tip is PredictionCardHoverTip { Card: MadScience }))
        {
            return [TinkerTimeOptions.RemoveVanillaCard(), .. tips];
        }

        return tips;
    }

    private static bool ShouldShowEffect(RunPredictionHistoryEntry entry, Player player)
    {
        var effect = entry.Trace?.Ancestors().FirstOrDefault(static frame =>
            frame.Parent?.Invocation.Action == PredictionActionKind.EventOption);
        if (effect?.Source is not RelicModel relic)
        {
            return true;
        }

        return effect.Invocation.Method?.Name switch
        {
            // Simulate the whole party, but show only the event owner's combat-end effects.
            nameof(AbstractModel.AfterCombatEnd) => relic.Owner == player,

            // The grant belongs to the event. Only its AfterObtained subtree follows the pickup setting.
            nameof(RelicModel.AfterObtained) => RelicPickupPrediction.IsPredictionEnabled(relic),

            _ => true
        };
    }

    private static RuntimeEventPredictionRegistry CreateRegistry()
    {
        var registry = new RuntimeEventPredictionRegistry();

        registry.Register<AromaOfChaos>("AROMA_OF_CHAOS.pages.INITIAL.options.LET_GO", TransformOneCard);

        registry.Register<BattlewornDummy>("BATTLEWORN_DUMMY.pages.INITIAL.options.SETTING_1", BattlewornDummySetting1);
        registry.Register<BattlewornDummy>("BATTLEWORN_DUMMY.pages.INITIAL.options.SETTING_2", BattlewornDummySetting2);
        registry.Register<BattlewornDummy>("BATTLEWORN_DUMMY.pages.INITIAL.options.SETTING_3", BattlewornDummySetting3);

        registry.Register<BrainLeech>("BRAIN_LEECH.pages.INITIAL.options.SHARE_KNOWLEDGE", BrainLeechShareKnowledge);
        registry.Register<BrainLeech>("BRAIN_LEECH.pages.INITIAL.options.RIP", BrainLeechRip);

        registry.Register<ColorfulPhilosophers>(
            static key => key.StartsWith(EventCardRewardOptions.PhilosopherPrefix, StringComparison.Ordinal),
            ColorfulPhilosophersOfferRewards);

        registry.Register<DollRoom>("DOLL_ROOM.pages.INITIAL.options.RANDOM", DollRoomChooseRandom);
        registry.Register<DollRoom>("DOLL_ROOM.pages.INITIAL.options.TAKE_SOME_TIME", DollRoomTakeSomeTime);
        registry.Register<DollRoom>("DOLL_ROOM.pages.INITIAL.options.EXAMINE", DollRoomExamine);

        registry.Register<EndlessConveyor>("ENDLESS_CONVEYOR.pages.INITIAL.options.OBSERVE_CHEF", UpgradeRandomCard);
        registry.Register<EndlessConveyor>("ENDLESS_CONVEYOR.pages.ALL.options.FRIED_EEL", EndlessConveyorFriedEel);
        registry.Register<EndlessConveyor>("ENDLESS_CONVEYOR.pages.ALL.options.JELLY_LIVER", TransformOneCard);
        registry.Register<EndlessConveyor>("ENDLESS_CONVEYOR.pages.ALL.options.SPICY_SNAPPY", UpgradeRandomCard);
        registry.Register<EndlessConveyor>(
            "ENDLESS_CONVEYOR.pages.ALL.options.SUSPICIOUS_CONDIMENT",
            OfferUniformPotion);

        registry.Register<InfestedAutomaton>("INFESTED_AUTOMATON.pages.INITIAL.options.STUDY", InfestedAutomatonStudy);
        registry.Register<InfestedAutomaton>(
            "INFESTED_AUTOMATON.pages.INITIAL.options.TOUCH_CORE",
            InfestedAutomatonTouchCore);

        registry.Register<LuminousChoir>("LUMINOUS_CHOIR.pages.INITIAL.options.OFFER_TRIBUTE", ObtainRandomRelic);

        registry.Register<MorphicGrove>("MORPHIC_GROVE.pages.INITIAL.options.GROUP", MorphicGroveGroup);

        registry.Register<MuseumOfTorture>("MUSEUM_OF_TORTURE.pages.DISPLAY.options.TAKE", MuseumOfTortureTakeRelic);

        registry.Register<PotionCourier>("POTION_COURIER.pages.INITIAL.options.RANSACK", PotionCourierRansack);

        registry.Register<PunchOff>("PUNCH_OFF.pages.INITIAL.options.NAB", PunchOffNab);
        registry.Register<PunchOff>("PUNCH_OFF.pages.INITIAL.options.I_CAN_TAKE_THEM", PunchOffFight);
        registry.Register<PunchOff>("PUNCH_OFF.pages.I_CAN_TAKE_THEM.options.FIGHT", PunchOffFight);

        // Ranwid already captured the selected potion and relic in the OnChosen closures.
        // Skip all three payments while draws and pickups are independent of the gold spent,
        // the potion slot freed and the relic removed.
        registry.Register<RanwidTheElder>(RanwidTheElder._potionChoiceKey, ObtainRandomRelic);
        registry.Register<RanwidTheElder>("RANWID_THE_ELDER.pages.INITIAL.options.GOLD", ObtainRandomRelic);
        registry.Register<RanwidTheElder>(RanwidTheElder._relicChoiceKey, RanwidTheElderGiveRelic);

        registry.Register<Reflections>("REFLECTIONS.pages.INITIAL.options.TOUCH_A_MIRROR", ReflectionsTouchAMirror);

        registry.Register<RoomFullOfCheese>("ROOM_FULL_OF_CHEESE.pages.INITIAL.options.GORGE", RoomFullOfCheeseGorge);

        // PickFight leads straight to ContinueFight without rolling the event RNG.
        registry.Register<RoundTeaParty>("ROUND_TEA_PARTY.pages.INITIAL.options.PICK_FIGHT", ObtainRandomRelic);
        registry.Register<RoundTeaParty>("ROUND_TEA_PARTY.pages.PICK_FIGHT.options.CONTINUE_FIGHT", ObtainRandomRelic);

        registry.Register<SlipperyBridge>(
            static key => key.Contains(".options.HOLD_ON_", StringComparison.Ordinal),
            SlipperyBridgeHoldOn);

        registry.Register<Symbiote>("SYMBIOTE.pages.INITIAL.options.KILL_WITH_FIRE", SymbioteKillWithFire);

        registry.Register<TabletOfTruth>(
            static key => key is "TABLET_OF_TRUTH.pages.INITIAL.options.DECIPHER_1"
                or "TABLET_OF_TRUTH.pages.DECIPHER_1.options.DECIPHER"
                or "TABLET_OF_TRUTH.pages.DECIPHER_2.options.DECIPHER"
                or "TABLET_OF_TRUTH.pages.DECIPHER_3.options.DECIPHER",
            TabletOfTruthDecipher);

        registry.Register<TheFutureOfPotions>(TheFutureOfPotions._choiceKey, TheFutureOfPotionsTrade);

        // Assume the player survives the damage before the potion offer.
        registry.Register<TheLegendsWereTrue>(
            "THE_LEGENDS_WERE_TRUE.pages.INITIAL.options.SLOWLY_FIND_AN_EXIT",
            OfferUniformPotion);

        registry.Register<ThisOrThat>("THIS_OR_THAT.pages.INITIAL.options.ORNATE", ObtainRandomRelic);

        registry.Register<TinkerTime>(TinkerTimeOptions.ByKey.ContainsKey, TinkerTimeChooseRiderEffect);
        foreach (var rider in TinkerTimeOptions.ByKey.Values.SelectMany(choices => choices.Riders))
        {
            registry.Register<TinkerTime>(
                TinkerTime.GetRiderLocKey(rider),
                (context, model, _) => TinkerTimeRiderChosen(context, model, rider));
        }

        registry.Register<TrashHeap>("TRASH_HEAP.pages.INITIAL.options.DIVE_IN", TrashHeapDiveIn);
        registry.Register<TrashHeap>("TRASH_HEAP.pages.INITIAL.options.GRAB", TrashHeapGrab);

        registry.Register<Trial>("TRIAL.pages.MERCHANT.options.GUILTY", TrialMerchantGuilty);
        registry.Register<Trial>("TRIAL.pages.NONDESCRIPT.options.GUILTY", TrialNondescriptGuilty);
        registry.Register<Trial>("TRIAL.pages.NONDESCRIPT.options.INNOCENT", TrialNondescriptInnocent);

        registry.Register<UnrestSite>("UNREST_SITE.pages.INITIAL.options.KILL", ObtainRandomRelic);

        registry.Register<WarHistorianRepy>(
            "WAR_HISTORIAN_REPY.pages.INITIAL.options.UNLOCK_CHEST",
            WarHistorianRepyUnlockChest);

        registry.Register<WaterfallOfObviousSecrets>(
            "WATERFALL_OF_OBVIOUS_SECRETS.pages.ENTER.options.BEAT_UP",
            ObtainRandomRelic);
        registry.Register<WaterfallOfObviousSecrets>(
            "WATERFALL_OF_OBVIOUS_SECRETS.pages.ENTER.options.NEGOTIATE",
            WaterfallOfObviousSecretsNegotiate);

        registry.Register<WelcomeToWongos>(
            "WELCOME_TO_WONGOS.pages.INITIAL.options.BARGAIN_BIN",
            WelcomeToWongosBuyBargainBin);
        registry.Register<WelcomeToWongos>("WELCOME_TO_WONGOS.pages.INITIAL.options.LEAVE", DowngradeRandomCard);

        registry.Register<Wellspring>("WELLSPRING.pages.INITIAL.options.BOTTLE", OfferUniformPotion);

        registry.Register<WhisperingHollow>("WHISPERING_HOLLOW.pages.INITIAL.options.GOLD", WhisperingHollowGold);
        registry.Register<WhisperingHollow>("WHISPERING_HOLLOW.pages.INITIAL.options.HUG", TransformOneCard);

        registry.Register<WuppyInTrouble>("WUPPY_IN_TROUBLE.pages.INITIAL.options.IGNORE", OfferUniformPotion);

        return registry;
    }

    private static void BattlewornDummySetting1(RunContext context, BattlewornDummy eventModel, EventOption _)
    {
        if (!TryFinishDummyCombat(context))
        {
            return;
        }

        OfferUniformPotion(context, eventModel);
    }

    private static void BattlewornDummySetting2(RunContext context, BattlewornDummy eventModel, EventOption _)
    {
        if (!TryFinishDummyCombat(context))
        {
            return;
        }

        var cards = eventModel.Owner!.Deck.Cards
            .Where(card => card.IsUpgradable)
            .ToList()
            .StableShuffle(eventModel.Rng)
            .Take(2);
        foreach (var card in cards)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }

    private static void BattlewornDummySetting3(RunContext context, BattlewornDummy eventModel, EventOption _)
    {
        if (!TryFinishDummyCombat(context))
        {
            return;
        }

        var player = eventModel.Owner!;
        var relic = RelicFactoryMirrors.PullNextRelicFromFront(context, player, eventModel.Rng).ToMutable();
        OfferAndObtainRelics(context, player, [RelicRewardMirrors.Create(relic, player, eventModel.Rng)]);
    }

    private static bool TryFinishDummyCombat(RunContext context)
    {
        if (!ModData.Settings.Allows(PredictionFairness.UnfairInAllModes))
        {
            return false;
        }

        // Assume victory before timeout. The dummy has fixed HP, but SetUniqueMonsterHpValue
        // still draws once. There are no ordinary room rewards before BattlewornDummy.Resume.
        context.Record(new RunSavePoint());
        context.RunState.Rng.Niche.NextInt(1);
        AfterCombatEndMirrors.AfterMonsterCombatEnd(context);
        return true;
    }

    private static void BrainLeechShareKnowledge(RunContext context, BrainLeech eventModel, EventOption _)
    {
        GenerateCardChoices(
            context,
            eventModel,
            eventModel.DynamicVars["FromCardChoiceCount"].IntValue,
            new CardSelectorPrefs(new LocString("", ""), 1),
            CardCreationOptions.ForNonCombatWithDefaultOdds([eventModel.Owner!.Character.CardPool]));
    }

    private static void BrainLeechRip(RunContext context, BrainLeech eventModel, EventOption _)
    {
        var player = eventModel.Owner!;
        var count = eventModel.DynamicVars["RewardCount"].IntValue;

        // Each reward is offered on its own page before the next one is created.
        for (var i = 0; i < count; i++)
        {
            var reward = CardRewardMirrors.Create(context, EventCardRewardOptions.BrainLeechRip(), 3, player);
            RewardsCmdMirrors.OfferCustom(context, player, [reward]);
        }
    }

    private static void ColorfulPhilosophersOfferRewards(
        RunContext context,
        ColorfulPhilosophers eventModel,
        EventOption option)
    {
        var player = eventModel.Owner!;
        var count = eventModel.DynamicVars.Cards.IntValue;
        List<Reward> rewards = [];
        foreach (var options in EventCardRewardOptions.PhilosopherRewards(player, option.TextKey))
        {
            rewards.Add(CardRewardMirrors.Create(context, options, count, player));
        }

        if (rewards.Count > 0)
        {
            RewardsCmdMirrors.OfferCustom(context, player, rewards);
        }
    }

    private static void DollRoomChooseRandom(RunContext context, DollRoom eventModel, EventOption _)
    {
        var choice = eventModel.Rng.NextItem(DollRoom._dolls);
        RelicCmdMirrors.Obtain(context, choice.relic.ToMutable(), eventModel.Owner!);
    }

    private static void DollRoomTakeSomeTime(RunContext context, DollRoom eventModel, EventOption _) =>
        OfferDollChoices(context, eventModel, 2);

    private static void DollRoomExamine(RunContext context, DollRoom eventModel, EventOption _) =>
        OfferDollChoices(context, eventModel, DollRoom._dolls.Length);

    private static void EndlessConveyorFriedEel(RunContext context, EndlessConveyor eventModel, EventOption _)
    {
        GenerateAndAddCardToDeck(
            context,
            eventModel,
            CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()]));
    }

    private static void InfestedAutomatonStudy(RunContext context, InfestedAutomaton eventModel, EventOption _)
    {
        GenerateAndAddCardToDeck(
            context,
            eventModel,
            CardCreationOptions.ForNonCombatWithDefaultOdds(
                [eventModel.Owner!.Character.CardPool],
                card => card.Type == CardType.Power));
    }

    private static void InfestedAutomatonTouchCore(RunContext context, InfestedAutomaton eventModel, EventOption _)
    {
        GenerateAndAddCardToDeck(
            context,
            eventModel,
            CardCreationOptions.ForNonCombatWithDefaultOdds(
                    [eventModel.Owner!.Character.CardPool],
                    card => card.EnergyCost is { Canonical: 0, CostsX: false })
                .WithFlags(CardCreationFlags.NoCardPoolModifications));
    }

    // Losing all gold before selection does not affect the transform pool or deck entry modifiers.
    private static void MorphicGroveGroup(RunContext context, MorphicGrove eventModel, EventOption _) =>
        TransformDeckCards(context, eventModel, MorphicGrove._transformCount);

    private static void MuseumOfTortureTakeRelic(RunContext context, MuseumOfTorture eventModel, EventOption option)
    {
        var player = eventModel.Owner!;
        var relic = RelicCmdMirrors.Obtain(context, eventModel._offeredRelic.ToMutable(), player);
        RandomCurses.AddToDeck(context, player, 1);

        // ViewDisplay already shows this relic's tip without setting EventOption.Relic.
        option.WithRelic(relic);
    }

    private static void PotionCourierRansack(RunContext context, PotionCourier eventModel, EventOption _) =>
        OfferUniformPotion(context, eventModel, PotionRarity.Uncommon);

    private static void PunchOffNab(RunContext context, PunchOff eventModel, EventOption _)
    {
        var player = eventModel.Owner!;
        CardPileCmdMirrors.AddCurseToDeck<Injury>(context, player);
        OfferAndObtainRelics(context, player, [RelicRewardMirrors.Create(player)]);
    }

    private static void PunchOffFight(RunContext context, PunchOff eventModel, EventOption _)
    {
        if (!ModData.Settings.Allows(PredictionFairness.UnfairInAllModes))
        {
            return;
        }

        // TakeThem only opens the confirmation page. Fight reuses the layout's monsters and HP rolls.
        context.Record(new RunSavePoint());
        AfterCombatEndMirrors.AfterMonsterCombatEnd(context);
        foreach (var player in context.RunState.Players)
        {
            // CombatRoom generates each player's normal rewards, then their extras, before any claims.
            // Only show the owner's extras. Populate in event order and display in reward page order.
            RewardsSetMirrors.GenerateMonsterCardReward(context, player);
            List<Reward> extras = [RelicRewardMirrors.Create(player), PotionRewardMirrors.Create(player)];
            if (player == eventModel.Owner)
            {
                OfferAndObtainRelics(context, player, extras);
                return;
            }

            RewardsSetMirrors.GenerateWithoutOffering(context, new RewardsSet(player).WithCustomRewards(extras));
        }
    }

    private static void RanwidTheElderGiveRelic(RunContext context, RanwidTheElder eventModel, EventOption _) =>
        ObtainRandomRelics(context, eventModel, 2);

    private static void ReflectionsTouchAMirror(RunContext context, Reflections eventModel, EventOption _)
    {
        var deck = eventModel.Owner!.Deck.Cards;
        // Each phase draws without replacement. A downgraded card can be picked again in the second phase.
        Apply([.. deck.Where(card => card.IsUpgraded)], 2, CardCmdMirrors.Downgrade);
        Apply([.. deck.Where(card => card.IsUpgradable)], 4, CardCmdMirrors.Upgrade);
        return;

        void Apply(List<CardModel> candidates, int count, Action<RunContext, CardModel> change)
        {
            for (var i = 0; i < count && candidates.Count > 0; i++)
            {
                var card = eventModel.Rng.NextItem(candidates)!;
                candidates.Remove(card);
                change(context, card);
            }
        }
    }

    private static void RoomFullOfCheeseGorge(RunContext context, RoomFullOfCheese eventModel, EventOption _)
    {
        GenerateCardChoices(
            context,
            eventModel,
            8,
            new CardSelectorPrefs(new LocString("", ""), 2),
            CardCreationOptions.ForNonCombatWithUniformOdds(
                    [eventModel.Owner!.Character.CardPool],
                    card => card.Rarity == CardRarity.Common)
                .WithFlags(CardCreationFlags.NoRarityModification));
    }

    private static void SlipperyBridgeHoldOn(RunContext context, SlipperyBridge eventModel, EventOption _)
    {
        // Start after the initial offer and assume the player survives each Hold On.
        // Mirror GetNewRandomCard here because patches can require selection state keyed by the live run.
        var removable = eventModel.Owner!.Deck.Cards.Where(card => card.IsRemovable).ToArray();
        var skipped = eventModel.SkippedRemovals ??= [];
        var count = ModData.Settings.SlipperyBridgeRerollPreviewCount;
        for (var i = 0; i < count && eventModel.RandomCardToLose is { } current; i++)
        {
            skipped.Add(current);
            var candidates = removable
                .Where(card => card.GetType() != current.GetType() && !skipped.Contains(card))
                .ToArray();

            // Exhaustion reopens the entire pool for this roll only. Keep the skipped instances.
            var next = eventModel.Rng.NextItem(candidates.Length > 0 ? candidates : removable);
            if (next == null)
            {
                break;
            }

            eventModel.RandomCardToLose = next;
            context.Record(new DeckRemovalOffered(next));
            context.Record(new PlayerDecisionPoint());
        }
    }

    private static void SymbioteKillWithFire(RunContext context, Symbiote eventModel, EventOption _) =>
        TransformDeckCards(context, eventModel, eventModel.DynamicVars.Cards.IntValue);

    private static void TabletOfTruthDecipher(RunContext context, TabletOfTruth eventModel, EventOption option)
    {
        var creature = eventModel.Owner!.Creature;
        var cost = eventModel.DynamicVars[TabletOfTruth._decipherHpLossKey].BaseValue;

        // Assume the player keeps deciphering. A lethal payment grants no upgrade, and the fifth
        // step upgrades the whole deck. Each earlier step can pick a multi-upgrade card again.
        while (eventModel.DecipherCount < 4 && cost < creature.MaxHp)
        {
            creature.SetMaxHpInternal(creature.MaxHp - cost);
            UpgradeRandomCard(context, eventModel, option);
            eventModel.DecipherCount++;
            cost = eventModel.GetDecipherCost();
        }
    }

    private static void TheFutureOfPotionsTrade(RunContext context, TheFutureOfPotions eventModel, EventOption option)
    {
        var options = EventCardRewardOptions.PotionTrade(eventModel, option);
        if (options == null)
        {
            return;
        }

        var player = eventModel.Owner!;
        var reward = CardRewardMirrors.Create(context, options, 3, player);
        reward.AfterGenerated += () =>
        {
            foreach (var card in reward.Cards)
            {
                CardCmdMirrors.Upgrade(context, card);
            }
        };

        RewardsCmdMirrors.OfferCustom(context, player, [reward]);
    }

    private static void TinkerTimeChooseRiderEffect(RunContext context, TinkerTime eventModel, EventOption option)
    {
        // Preview each alternative independently, without adding either one to the deck.
        var cards = TinkerTimeOptions.ByKey[option.TextKey]
            .CreatePreviews(eventModel.Owner!, eventModel.Rng)
            .Select(card => ModifyCardBeingAddedToDeckMirrors.Invoke(context, card, out _))
            .ToArray();

        context.Record(new DeckCardChoicesGenerated(DeckCardChoiceScreen.EventOption, cards));
        context.Record(new PlayerDecisionPoint());
    }

    private static void TinkerTimeRiderChosen(RunContext context, TinkerTime eventModel, TinkerTime.RiderEffect rider)
    {
        var card = RunStateMirrors.CreateCard<MadScience>(context, eventModel.Owner!);
        card.TinkerTimeType = eventModel.ChosenCardType;
        card.TinkerTimeRider = rider;
        CardPileCmdMirrors.AddToDeck(context, card);
    }

    private static void TrashHeapDiveIn(RunContext context, TrashHeap eventModel, EventOption _)
    {
        var relic = eventModel.Rng.NextItem(TrashHeap.Relics)!;
        RelicCmdMirrors.Obtain(context, relic.ToMutable(), eventModel.Owner!);
    }

    private static void TrashHeapGrab(RunContext context, TrashHeap eventModel, EventOption _)
    {
        var selected = eventModel.Rng.NextItem(TrashHeap.Cards)!;
        var card = RunStateMirrors.CreateCard(context, selected, eventModel.Owner!);
        CardPileCmdMirrors.AddToDeck(context, card, isRandom: true);
    }

    private static void TrialMerchantGuilty(RunContext context, Trial eventModel, EventOption _)
    {
        CardPileCmdMirrors.AddCurseToDeck<Regret>(context, eventModel.Owner!);
        ObtainRandomRelics(context, eventModel, 2);
    }

    private static void TrialNondescriptGuilty(RunContext context, Trial eventModel, EventOption _)
    {
        var player = eventModel.Owner!;
        List<Reward> rewards = [];
        for (var i = 0; i < 2; i++)
        {
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool]);
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void TrialNondescriptInnocent(RunContext context, Trial eventModel, EventOption _)
    {
        // Doubt and any copies it generates are eligible for the same selection.
        CardPileCmdMirrors.AddCurseToDeck<Doubt>(context, eventModel.Owner!);
        TransformDeckCards(context, eventModel, 2);
    }

    private static void WarHistorianRepyUnlockChest(RunContext context, WarHistorianRepy eventModel, EventOption option)
    {
        var player = eventModel.Owner!;

        // Both chest options use the same key. Only the initial solo choice leaves spare keys.
        var keepSpareKeys = context.RunState.Players.Count == 1 && option.OnChosen == eventModel.InitialUnlockChest;
        foreach (var key in player.Deck.Cards.OfType<LanternKey>().ToArray())
        {
            CardPileCmdMirrors.RemoveFromDeck(context, key);
            if (keepSpareKeys)
            {
                break;
            }
        }

        OfferAndObtainRelics(context, player, [
            PotionRewardMirrors.Create(player),
            PotionRewardMirrors.Create(player),
            RelicRewardMirrors.Create(player),
            RelicRewardMirrors.Create(player)
        ]);
    }

    private static void WaterfallOfObviousSecretsNegotiate(
        RunContext context,
        WaterfallOfObviousSecrets eventModel,
        EventOption _)
    {
        GenerateAndAddCardToDeck(
            context,
            eventModel,
            new CardCreationOptions(
                    [eventModel.Owner!.Character.CardPool],
                    CardCreationSource.Other,
                    CardRarityOddsType.Uniform,
                    card => card.Rarity == CardRarity.Rare)
                .WithFlags(CardCreationFlags.NoUpgradeRoll));
    }

    private static void WelcomeToWongosBuyBargainBin(RunContext context, WelcomeToWongos eventModel, EventOption _)
    {
        var player = eventModel.Owner!;
        var relic = RelicFactoryMirrors.PullNextRelicFromFront(
            context,
            player,
            RelicRarity.Common,
            static relic => relic.IsAllowedInShops);
        RelicCmdMirrors.Obtain(context, relic.ToMutable(), player);
    }

    private static void WhisperingHollowGold(RunContext context, WhisperingHollow eventModel, EventOption _)
    {
        var player = eventModel.Owner!;
        RewardsCmdMirrors.OfferCustom(context, player, [
            PotionRewardMirrors.Create(player),
            PotionRewardMirrors.Create(player)
        ]);
    }

    private static void GenerateAndAddCardToDeck(RunContext context, EventModel eventModel, CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, eventModel.Owner!, 1, options);
        if (cards.Count > 0)
        {
            CardPileCmdMirrors.AddToDeck(context, cards[0].Card, isRandom: true);
        }
    }

    private static void GenerateCardChoices(
        RunContext context,
        EventModel eventModel,
        int count,
        CardSelectorPrefs prefs,
        CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, eventModel.Owner!, count, options);
        CardSelectCmdMirrors.FromSimpleGridForRewards(context, cards, prefs);
    }

    private static void ObtainRandomRelic(RunContext context, EventModel eventModel, EventOption _) =>
        ObtainRandomRelics(context, eventModel, 1);

    private static void ObtainRandomRelics(RunContext context, EventModel eventModel, int count)
    {
        var player = eventModel.Owner!;
        for (var i = 0; i < count; i++)
        {
            // Finish each pickup before drawing the next relic from the same run.
            var relic = RelicFactoryMirrors.PullNextRelicFromFront(context, player, eventModel.Rng);
            RelicCmdMirrors.Obtain(context, relic.ToMutable(), player);
        }
    }

    private static void OfferAndObtainRelics(RunContext context, Player player, List<Reward> rewards)
    {
        // Generate the whole page first. Assume the player takes relics in display order.
        // Taking War Paint and Whetstone in reverse order can change both sets of upgrade targets.
        // TODO: When RunContext supports forking, branch after generation to preview each relic as the first pickup.
        var offers = RewardsCmdMirrors.OfferCustom(context, player, rewards);
        foreach (var reward in offers.OfType<RelicReward>())
        {
            if (reward.Relic is { } relic)
            {
                RelicCmdMirrors.Obtain(context, relic, player);
            }
        }
    }

    private static void OfferDollChoices(RunContext context, DollRoom eventModel, int count)
    {
        // HP loss does not advance the event RNG. Stop at the next page, before the player picks a doll.
        var dolls = DollRoom._dolls.ToList().StableShuffle(eventModel.Rng);
        context.Record(new RelicChoicesGenerated([.. dolls.Take(count).Select(choice => choice.relic)]));
        context.Record(new PlayerDecisionPoint());
    }

    private static void OfferUniformPotion(RunContext context, EventModel eventModel, EventOption _) =>
        OfferUniformPotion(context, eventModel);

    private static void OfferUniformPotion(RunContext context, EventModel eventModel, PotionRarity? rarity = null)
    {
        var player = eventModel.Owner!;
        var potion = EventPotions.PickUniformPotion(
            eventModel,
            player.PlayerRng.Rewards,
            context.RunDecisionProviders,
            rarity);
        if (potion != null)
        {
            // A preset reward keeps Populate from rolling a second potion by rarity.
            var reward = PotionRewardMirrors.Create(PotionFactoryMirrors.CreatePreview(potion), player);
            RewardsCmdMirrors.OfferCustom(context, player, [reward]);
        }
    }

    private static void TransformOneCard(RunContext context, EventModel eventModel, EventOption _) =>
        TransformDeckCards(context, eventModel, 1);

    private static void TransformDeckCards(RunContext context, EventModel eventModel, int count)
    {
        var cards = CardSelectCmdMirrors.FromDeckForTransformation(
            context,
            eventModel.Owner!,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, count),
            out var isSelectionDetermined);
        if (!isSelectionDetermined)
        {
            var choices = DeckTransformPreview.Calculate(context, cards, count, eventModel.Rng);
            context.Record(new DeckTransformChoicesGenerated(choices));
            return;
        }

        // Automatic selection follows deck order. Each TransformToRandom resolves before the next roll.
        foreach (var card in cards)
        {
            CardCmdMirrors.Transform(context, [new CardTransformation(card)], eventModel.Rng);
        }
    }

    private static void UpgradeRandomCard(RunContext context, EventModel eventModel, EventOption _)
    {
        var candidates = eventModel.Owner!.Deck.Cards.Where(candidate => candidate.IsUpgradable);
        if (eventModel.Rng.NextItem(candidates) is { } card)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }

    private static void DowngradeRandomCard(RunContext context, EventModel eventModel, EventOption _)
    {
        var candidates = eventModel.Owner!.Deck.Cards.Where(candidate => candidate.IsUpgraded);
        if (eventModel.Rng.NextItem(candidates) is { } card)
        {
            CardCmdMirrors.Downgrade(context, card);
        }
    }
}

internal sealed class RuntimeEventPredictionRegistry
{
    /// <summary>Simulates a choice on the copied event and option. The entry point projects the resulting history.</summary>
    /// <remarks>Use <see cref="EventOption.WithRelic(RelicModel)"/> on the copy to omit an already displayed relic.</remarks>
    public delegate void Handler<in TEvent>(RunContext context, TEvent eventModel, EventOption option)
        where TEvent : EventModel;

    private readonly Dictionary<Type, List<Registration>> _registrations = [];

    public IEnumerable<Type> RegisteredTypes => _registrations.Keys;

    public void Register<TEvent>(string key, Handler<TEvent> handler) where TEvent : EventModel =>
        Register(textKey => textKey == key, handler);

    public void Register<TEvent>(Predicate<string> matches, Handler<TEvent> handler) where TEvent : EventModel
    {
        if (!_registrations.TryGetValue(typeof(TEvent), out var registrations))
        {
            registrations = [];
            _registrations.Add(typeof(TEvent), registrations);
        }

        registrations.Add(new Registration(
            matches,
            (context, eventModel, option) => handler(context, (TEvent)eventModel, option)));
    }

    public bool TryResolve(
        EventModel source,
        string key,
        [NotNullWhen(true)] out Handler<EventModel>? handler)
    {
        if (_registrations.TryGetValue(source.GetType(), out var registrations) &&
            registrations.FirstOrDefault(candidate => candidate.Matches(key)) is { } match)
        {
            handler = match.Predict;
            return true;
        }

        handler = null;
        return false;
    }

    private sealed record Registration(Predicate<string> Matches, Handler<EventModel> Predict);
}
