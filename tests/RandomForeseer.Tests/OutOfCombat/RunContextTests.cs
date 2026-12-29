using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Timeline;
using MegaCrit.Sts2.Core.Unlocks;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.ObjectGraph;
using RandomForeseer.Runtime.Mirrors;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.OutOfCombat;

using Runtime = RandomForeseer.OutOfCombat.Runtime;

/// <summary>
/// Checks that <see cref="RunContext"/> excludes stale players and runs from mod-held state.
/// Both run capture and <see cref="ModelSnapshotCopier"/> omit pending work inside mod collections.
/// Verifies deferred merchant card registration, shared RNG and choice identity across <see cref="RunContext"/> roots.
/// Checks that <see cref="RunContext.Fork"/> continues reward progress independently and shares the captured map.
/// Checks isolated relic offers and pickup through <see cref="RewardsCmdMirrors"/> and <see cref="RelicCmdMirrors"/>,
/// monster card offers through <see cref="RewardsSetMirrors"/>, and ordered reward and
/// <see cref="CardCmdMirrors"/> snapshots in <see cref="Runtime.RunPredictionProjector"/>.
/// Checks fair-mode visibility through <see cref="RunPredictionHistoryExtensions"/>.
/// Covers isolated acquisition through <see cref="PotionCmdMirrors"/> and <see cref="CardPileCmdMirrors"/>,
/// including derived deck copies, batch transformations and nested pickup effects. Compares both pickup
/// orders through <see cref="Runtime.RuntimeNeowsBonesPrediction"/>. Checks history-derived choices in
/// <see cref="CardSelectCmdMirrors"/> and <see cref="DeckTransformPreview"/>, including pick positions
/// when a card lacks a legal replacement, and unregistered overrides
/// in <see cref="MethodMirrorRegistry{TDelegate}"/>.
/// </summary>
/// <remarks>Uses real run and offer data without starting a network session or opening selection screens.</remarks>
[Collection(GameTestCollection.Name)]
public sealed class RunContextTests() : GameTestBase(isolateGraphSourceServices: true)
{
    [Fact]
    public void ForkContinuesRewardProgressWithoutConsumingTheParentsNextReward()
    {
        var (run, player) = CreateRun();
        run.Map = StandardActMap.CreateFor(run, false);
        ModelDb.Inject(typeof(SilverCrucible));
        var crucible = (SilverCrucible)ModelDb.Relic<SilverCrucible>().ToMutable();
        player.AddRelicInternal(crucible, silent: true);

        using var parent = new RunContext(run);
        var owner = parent.GetClone(player);
        var relic = parent.GetClone(crucible);
        var first = owner.PlayerRng.Rewards.NextUnsignedLong();
        relic.TimesUsed++;

        using var branch = parent.Fork();
        Assert.NotSame(run.Map, parent.RunState.Map);
        Assert.Same(parent.RunState.Map, branch.RunState.Map);

        var next = branch.GetClone(owner).PlayerRng.Rewards.NextUnsignedLong();
        var branchRelic = branch.GetClone(relic);
        Assert.Equal(1, branchRelic.TimesUsed);
        branchRelic.TimesUsed++;

        Assert.Equal(1, relic.TimesUsed);
        Assert.Equal(next, owner.PlayerRng.Rewards.NextUnsignedLong());
        Assert.Equal(0, crucible.TimesUsed);
        Assert.Equal(first, player.PlayerRng.Rewards.NextUnsignedLong());
    }

    [Fact]
    public void RunModelKeepsOnlyCurrentPlayersWhenRunsShareNetIds()
    {
        var (oldRun, oldPlayer) = CreateRun();
        var (run, player) = CreateRun(multiplayer: true);
        var teammate = run.Players[1];
        var model = AddPlayerState(run);

        // A mod singleton can carry the same dictionary across runs. Both first players have NetId 1.
        model.Flags[oldPlayer] = false;
        model.Flags[player] = true;
        model.Flags[teammate] = false;
        model.PreviousPlayer = oldPlayer;
        model.PreviousRun = oldRun;

        using var context = new RunContext(run);
        var copy = context.GetClone(model);

        Assert.Equal(2, copy.Flags.Count);
        Assert.True(copy.Flags[context.GetClone(player)]);
        Assert.False(copy.Flags[context.GetClone(teammate)]);
        Assert.Null(copy.PreviousPlayer);
        Assert.Null(copy.PreviousRun);

        Assert.False(model.Flags[oldPlayer]);
        Assert.Same(oldPlayer, model.PreviousPlayer);
        Assert.Same(oldRun, model.PreviousRun);
    }

    [Fact]
    public void PendingTasksAreRemovedWithoutDiscardingTheirDictionary()
    {
        var (run, player) = CreateRun();
        var model = AddPlayerState(run);
        model.Pending[player] = Task.CompletedTask;

        using var context = new RunContext(run);
        var snapshot = ModelSnapshotCopier.Copy(model);

        Assert.Empty(context.GetClone(model).Pending);
        Assert.Empty(snapshot.Pending);
        Assert.True(model.Pending.ContainsKey(player));
    }

    [Fact]
    public void DeferredInventoryRegistersItsCardAndContinuesTheShopStream()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anger));
        var offer = ModelDb.Card<Anger>().ToMutable();
        run.AddCard(offer, player);
        var entry = new MerchantCardEntry(player, [], CardType.Attack)
        {
            CreationResult = new CardCreationResult(offer)
        };
        var inventory = new MerchantInventory(player, [entry], [], [], [], null, []);
        var shops = player.PlayerRng.Shops;
        var options = CardCreationOptions.ForNonCombatWithDefaultOdds([]).WithRngOverride(shops);
        var expected = shops.Clone();
        var first = expected.NextUnsignedLong();

        using var context = new RunContext(run);
        context.CopyCardCreationOptions(options).RngOverride!.NextUnsignedLong();
        Assert.Throws<InvalidOperationException>(() => context.GetClone(offer));

        context.CopyMerchantInventory(inventory);
        var copiedEntry = context.GetClone(entry);
        var copiedShops = copiedEntry.Player.PlayerRng.Shops;

        Assert.True(context.RunState.ContainsCard(copiedEntry.CreationResult!.Card));
        Assert.Equal(expected.NextUnsignedLong(), copiedShops.NextUnsignedLong());
        Assert.Equal(first, shops.NextUnsignedLong());
    }

    [Fact]
    public void EventChoiceResolvesAgainstTheCopiedPlayerAndEventStream()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(TheFutureOfPotions));
        ModelDb.Inject(typeof(BlockPotion));
        var potion = ModelDb.Potion<BlockPotion>().ToMutable();
        player.AddPotionInternal(potion, silent: true);
        var source = (TheFutureOfPotions)ModelDb.Event<TheFutureOfPotions>().ToMutable();

        // Bind the owner after construction to avoid formatting character text through the live localizer.
        var option = new EventOption(
            source,
            () => source.Trade(potion),
            source.ChoiceTitle,
            source.ChoiceDescription,
            TheFutureOfPotions._choiceKey,
            Enumerable.Repeat<IHoverTip>(default(HoverTip), 1));
        source.Owner = player;
        source.Rng = new Rng(42);
        source._currentOptions = [option];
        var type = source.PotionToCardType[potion];

        using var context = new RunContext(run);
        var copy = context.CopyEvent(source);
        var expected = source.Rng.Clone();
        var first = expected.NextUnsignedLong();

        Assert.Same(context.GetClone(player), copy.Owner);
        Assert.Same(context.CopyEventOption(option), Assert.Single(copy.CurrentOptions));
        Assert.Equal(type, copy._cardTypes![Assert.Single(copy.Owner!.Potions)]);
        Assert.Equal(first, copy.Rng.NextUnsignedLong());
        Assert.Equal(expected.NextUnsignedLong(), context.CopyRng(source.Rng).NextUnsignedLong());
        Assert.Equal(first, source.Rng.NextUnsignedLong());
    }

    [Fact]
    public void ExtraCardRewardKeepsTheCurrentEncounterAndEventStreamWithoutCombatCardsOrLiveServices()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(BattlewornDummyEventV1Encounter));
        ModelDb.Inject(typeof(Anger));

        var deckCard = ModelDb.Card<Anger>().ToMutable();
        run.AddCard(deckCard, player);
        player.Deck.AddInternal(deckCard, silent: true);

        var room = new CombatRoom(ModelDb.Encounter<BattlewornDummyEventV1Encounter>().ToMutable(), run);
        run._currentRooms.Add(room);
        room.CombatState.AddPlayer(player);
        player.ResetCombatState();
        var combatCard = room.CombatState.CloneCard(deckCard);
        player.AfterCombatEnd();

        var rng = new Rng(42);
        var options = CardCreationOptions.ForNonCombatWithDefaultOdds([]).WithRngOverride(rng);
        // Only the service reference matters. Opening a network session would require platform services.
        var sync = (PlayerChoiceSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(PlayerChoiceSynchronizer));
        var reward = new CardReward(options, 3, player, sync, new CardSelectorStack(run));
        room.AddExtraReward(player, reward);

        using var context = new RunContext(run);
        var copied = context.CopyCardReward(reward);
        var expected = new Rng(42);

        var copiedPlayer = context.GetClone(player);
        var copiedRoom = Assert.IsType<CombatRoom>(context.RunState.CurrentRoom);
        Assert.Same(copied, Assert.Single(copiedRoom.ExtraRewards[copiedPlayer]));
        Assert.IsType<BattlewornDummyEventV1Encounter>(copiedRoom.Encounter);
        Assert.NotSame(room.Encounter, copiedRoom.Encounter);
        Assert.Same(copiedRoom.CombatState, copiedPlayer.Creature.CombatState);
        Assert.Same(copiedPlayer, copiedPlayer.PlayerCombatState!._player);
        Assert.Same(context.GetClone(room.CombatState._allCards), copiedRoom.CombatState._allCards);
        Assert.Empty(copiedRoom.CombatState._allCards);
        Assert.True(room.CombatState.ContainsCard(combatCard));
        Assert.True(context.RunState.ContainsCard(Assert.Single(copiedPlayer.Deck.Cards)));

        Assert.Null(copied._synchronizer);
        Assert.Null(copied._selectorStack);
        Assert.Equal(expected.NextUnsignedLong(), copied.RerollOptions.RngOverride!.NextUnsignedLong());
        Assert.Equal(expected.NextUnsignedLong(), context.CopyRng(rng).NextUnsignedLong());
        Assert.Equal(new Rng(42).NextUnsignedLong(), rng.NextUnsignedLong());
    }

    [Fact]
    public void GeneratedAndPresetRewardsShareUpgradeUsesOnlyOnTheCopy()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(MockCardPool));
        ModelDb.Inject(typeof(SilverCrucible));
        var crucible = (SilverCrucible)ModelDb.Relic<SilverCrucible>().ToMutable();
        player.AddRelicInternal(crucible, silent: true);
        crucible.TimesUsed = crucible.DynamicVars.Cards.IntValue - 2;

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var pool = MockCardPool.Create(ModelDb.Card<Anger>());
        CardReward Generate() =>
            CardRewardMirrors.Create(context, CardCreationOptions.ForNonCombatWithUniformOdds([pool]), 1, copy);

        var preset = CardRewardMirrors.Create(
            context,
            [RunStateMirrors.CreateCard<Anger>(context, copy)],
            CardCreationSource.Other,
            copy,
            CardCreationOptions.ForNonCombatWithDefaultOdds([]));
        var page = RewardsCmdMirrors.OfferCustom(context, copy, [Generate(), preset, Generate()]).Cast<CardReward>();

        Assert.Equal([true, true, false], page.Select(reward => Assert.Single(reward.Cards).IsUpgraded));
        Assert.Equal(2, crucible.DisplayAmount);
    }

    [Fact]
    public void MonsterCardOfferFollowsPotionAndGoldRollsAndConsumesOnlyTheCopiedModifier()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(IroncladCardPool));
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(PommelStrike));
        ModelDb.Inject(typeof(ShrugItOff));
        ModelDb.Inject(typeof(SilkenTress));
        ModelDb.Inject(typeof(Glam));
        player.UnlockState._unlockedEpochIds.UnionWith(EpochModel.AllEpochIds);
        var pool = player.Character.CardPool;
        pool._allCards = [ModelDb.Card<Anger>(), ModelDb.Card<PommelStrike>(), ModelDb.Card<ShrugItOff>()];
        player.PlayerOdds.PotionReward.OverrideCurrentValue(0f);
        var relic = ModelDb.Relic<SilkenTress>().ToMutable();
        player.AddRelicInternal(relic, silent: true);

        // No potion drops. The potion check, gold and first rarity roll precede the first card pick.
        var rewards = player.PlayerRng.Rewards.Clone();
        var untouched = rewards.Clone().NextUnsignedLong();
        rewards.Advance(3);
        var first = rewards.NextItem(pool.AllCards)!;

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var offer = RewardsSetMirrors.GenerateMonsterCardReward(context, copy);

        Assert.Equal(0.1f, copy.PlayerOdds.PotionReward.CurrentValue);
        Assert.Equal(first.Id, offer.Cards.First().Id);
        Assert.All(offer.Cards, card => Assert.IsType<Glam>(card.Enchantment));
        Assert.True(context.GetClone(relic).IsUsedUp);
        Assert.False(relic.IsUsedUp);
        Assert.Equal(untouched, player.PlayerRng.Rewards.NextUnsignedLong());
        Assert.Equal(0f, player.PlayerOdds.PotionReward.CurrentValue);
    }

    [Fact]
    public void OfferedRewardsKeepTheirSourceAndProjectInOrderAcrossPages()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(TheFutureOfPotions));
        ModelDb.Inject(typeof(MockCardPool));
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(PommelStrike));
        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var source = ModelDb.Event<TheFutureOfPotions>().ToMutable();

        void Offer(CardModel card)
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds([MockCardPool.Create(card)]);
            var reward = CardRewardMirrors.Create(context, options, 1, copy);
            reward.AfterGenerated += () => CardCmdMirrors.Upgrade(context, reward.Cards.Single());
            RewardsCmdMirrors.OfferCustom(context, copy, [reward]);
        }

        using (context.BeginAction(source, PredictionActionKind.EventOption))
        {
            Offer(ModelDb.Card<Anger>());
        }
        Offer(ModelDb.Card<PommelStrike>());

        var pages = context.RunHistory.Where(entry => entry.Event is CardRewardOffered);
        Assert.Collection(
            pages,
            page => Assert.Same(source, page.Trace?.Source),
            page => Assert.Null(page.Trace));

        var bundles = new Runtime.RunPredictionProjector(ModSettings.Default).Project(context.RunHistory)
            .Cast<PredictionCardBundleHoverTip>()
            .ToList();
        Assert.Null(bundles[0].Source); // Event traces have no card badge.
        var cards = bundles.Select(bundle => Assert.Single(bundle.Cards)).ToList();
        Assert.Equal([typeof(Anger), typeof(PommelStrike)], cards.Select(card => card.GetType()));
        Assert.All(cards, card => Assert.True(card.IsUpgraded));
    }

    [Fact]
    public void FairModeKeepsOnlyResultsObservableBeforeTheFirstSave()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(PommelStrike));
        using var context = new RunContext(run);
        var copy = context.GetClone(player);

        context.Record(new PlayerDecisionPoint());
        CardSelectCmdMirrors.FromChooseACardScreen(context, [RunStateMirrors.CreateCard<Anger>(context, copy)]);
        CardPileCmdMirrors.AddToDeck(
            context,
            RunStateMirrors.CreateCard<PommelStrike>(context, copy),
            isRandom: true);
        // The optional card alone cannot guarantee a selection screen after the grant.
        var prefs = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1);
        CardSelectCmdMirrors.FromDeckForTransformation(context, copy, prefs, out _);
        context.Record(new RunSavePoint());
        context.Record(new PlayerDecisionPoint());

        var visible = new Runtime.RunPredictionProjector(new ModSettings { FairModeEnabled = true });
        var tip = Assert.Single(visible.Project(context.RunHistory));
        var offer = Assert.IsType<PredictionCardBundleHoverTip>(tip);
        Assert.IsType<Anger>(Assert.Single(offer.Cards));

        Assert.IsType<PommelStrike>(Assert.Single(copy.Deck.Cards));
        var full = new Runtime.RunPredictionProjector(new ModSettings { FairModeEnabled = false });
        Assert.Contains(full.Project(context.RunHistory), tip => tip is PredictionCardHoverTip { Card: PommelStrike });
    }

    [Fact]
    public void DeckChangesAccumulateOnTheCopyAndProjectAtTheTimeOfEachChange()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(Swift));
        var original = CardPreviewUtils.CreateCard(ModelDb.Card<Anger>(), player);
        player.Deck.AddInternal(original, silent: true);

        using var context = new RunContext(run);
        var card = Assert.Single(context.GetClone(player).Deck.Cards);
        CardCmdMirrors.Upgrade(context, card);
        CardCmdMirrors.Enchant<Swift>(context, card, 2);

        var tips = new Runtime.RunPredictionProjector(ModSettings.Default).Project(context.RunHistory)
            .Cast<PredictionCardHoverTip>()
            .ToList();
        Assert.Equal(2, tips.Count);
        Assert.True(tips[0].Card.IsUpgraded);
        Assert.Null(tips[0].Card.Enchantment);
        Assert.Equal(2, Assert.IsType<Swift>(tips[1].Card.Enchantment).Amount);
        Assert.True(card.IsUpgraded);
        Assert.IsType<Swift>(card.Enchantment);
        Assert.False(original.IsUpgraded);
        Assert.Null(original.Enchantment);
    }

    [Fact]
    public void RelicOffersAdvanceOnlyTheCopiedBagsWithoutGrantingRelics()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(SilverCrucible));
        ModelDb.Inject(typeof(OldCoin));
        var coin = ModelDb.Relic<OldCoin>();
        player.RelicGrabBag.Populate([coin], new Rng(1));
        run.SharedRelicGrabBag.Populate([coin], new Rng(2));

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var crucible = (SilverCrucible)ModelDb.Relic<SilverCrucible>().ToMutable();
        var preset = RelicRewardMirrors.Create(crucible, copy);
        var drawn = RelicRewardMirrors.Create(coin.Rarity, copy);
        var expected = copy.PlayerRng.Rewards.Clone();

        RewardsCmdMirrors.OfferCustom(context, copy, [preset, drawn]);

        crucible.TimesUsed++;
        var offers = context.RunHistory.Select(entry => entry.Event).OfType<RelicRewardOffered>();
        Assert.Collection(
            offers,
            offer => Assert.Equal(0, Assert.IsType<SilverCrucible>(offer.Snapshot).TimesUsed),
            offer => Assert.IsType<OldCoin>(offer.Snapshot));
        Assert.Equal(expected.NextUnsignedLong(), copy.PlayerRng.Rewards.NextUnsignedLong());
        Assert.Empty(copy.Relics);
        Assert.False(copy.RelicGrabBag.Contains(coin));
        Assert.False(context.RunState.SharedRelicGrabBag.Contains(coin));
        Assert.True(player.RelicGrabBag.Contains(coin));
        Assert.True(run.SharedRelicGrabBag.Contains(coin));
    }

    [Fact]
    public void SwappingPickupsChangesUpgradeTargetsButKeepsTheCurseRollIsolated()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(NeowsBones));
        ModelDb.Inject(typeof(NeowsTorment));
        ModelDb.Inject(typeof(NeowsFury));
        ModelDb.Inject(typeof(SmallCapsule));
        ModelDb.Inject(typeof(Whetstone));
        ModelDb.Inject(typeof(CurseCardPool));
        ModelDb.Inject(typeof(Clumsy));
        ModelDb.Inject(typeof(Injury));
        var stone = ModelDb.Relic<Whetstone>();
        player.RelicGrabBag.Populate([stone], new Rng(1));
        player.RelicGrabBag.MoveToFallback(stone);
        CardModel[] curses = [ModelDb.Card<Clumsy>(), ModelDb.Card<Injury>()];
        ModelDb.CardPool<CurseCardPool>()._allCards = curses;
        var original = player.PlayerRng.NonCombatGeneration.Clone();
        var bones = (NeowsBones)ModelDb.Relic<NeowsBones>().ToMutable();
        player.AddRelicInternal(bones, silent: true);
        var torment = ModelDb.Relic<NeowsTorment>().ToMutable();
        var capsule = ModelDb.Relic<SmallCapsule>().ToMutable();

        var forward = Simulate(torment, capsule);
        var reverse = Simulate(capsule, torment);

        // Project just the nested upgrades so the test doesn't need Godot relic icons.
        var upgrades = forward.History.Where(entry => entry.Event is DeckCardUpgraded).ToArray();
        var visible = new Runtime.RunPredictionProjector(ModSettings.Default).Project(upgrades);
        Assert.Contains(visible, tip => tip is PredictionCardHoverTip { Card: NeowsFury });
        var hideWhetstone = new ModSettings { RelicPickupPredictionEnabled = false };
        var hideCapsule = new ModSettings { AncientRelicPickupPredictionEnabled = false };
        Assert.Empty(new Runtime.RunPredictionProjector(hideWhetstone).Project(upgrades));
        Assert.Empty(new Runtime.RunPredictionProjector(hideCapsule).Project(upgrades));

        // The reward page already shows both relics. With their effects hidden, the final
        // curse beyond the save must not make the projector add a pickup-order heading.
        Assert.Empty(new Runtime.NeowsBonesProjector(hideCapsule).Project(forward));

        Assert.DoesNotContain(reverse.History, entry => entry.Event is DeckCardUpgraded);
        Assert.Empty(player.Deck.Cards);
        Assert.IsType<NeowsBones>(Assert.Single(player.Relics));
        Assert.Null(torment.Owner);
        Assert.Null(capsule.Owner);
        Assert.Equal(original.NextUnsignedLong(), player.PlayerRng.NonCombatGeneration.NextUnsignedLong());

        Runtime.RuntimeNeowsBonesPrediction.Outcome Simulate(RelicModel first, RelicModel second)
        {
            using var context = new RunContext(run);
            var copy = context.GetClone(player);
            var outcome = Runtime.RuntimeNeowsBonesPrediction.SimulateOrder(
                context,
                context.GetClone(bones),
                context.CopyRelicForPickup(first),
                context.CopyRelicForPickup(second),
                saveAfterEvent: true);

            var rolls = original.Clone();
            rolls.Advance(1); // Whetstone shuffles even when there are no attacks.
            var grants = outcome.History.Where(entry => entry.Event is DeckCardAdded).ToArray();
            var tips = new Runtime.RunPredictionProjector(ModSettings.Default).Project(grants);
            var curse = Assert.Single(tips.OfType<PredictionCardHoverTip>());
            Assert.IsType<NeowsBones>(curse.Source);
            Assert.Equal(rolls.NextItem(curses)!.Id, curse.Card.Id);
            Assert.Equal(rolls.NextUnsignedLong(), copy.PlayerRng.NonCombatGeneration.NextUnsignedLong());
            return outcome;
        }
    }

    [Fact]
    public void DeckEntryAppliesModifiersAndCopiesButProjectsOnlyTheOriginalDraw()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(MoltenEgg));
        ModelDb.Inject(typeof(BingBong));
        player.AddRelicInternal(ModelDb.Relic<MoltenEgg>().ToMutable(), silent: true);
        player.AddRelicInternal(ModelDb.Relic<BingBong>().ToMutable(), silent: true);

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        CardPileCmdMirrors.AddToDeck(context, RunStateMirrors.CreateCard<Anger>(context, copy), isRandom: true);

        Assert.Equal(2, copy.Deck.Cards.Count);
        Assert.All(copy.Deck.Cards, card => Assert.True(card.IsUpgraded));
        var additions = context.RunHistory.Select(entry => entry.Event).OfType<DeckCardAdded>();
        Assert.Equal([true, true], additions.Select(entry => entry.Snapshot.IsUpgraded));
        var tip = Assert.Single(new Runtime.RunPredictionProjector(ModSettings.Default).Project(context.RunHistory));
        Assert.True(Assert.IsType<PredictionCardHoverTip>(tip).Card.IsUpgraded);
        Assert.Empty(player.Deck.Cards);
    }

    [Fact]
    public void PendingTransformsGroupModifiedResultsByPickAndOnlyAdvanceTheSimulatedSelection()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(MockCardPool));
        ModelDb.Inject(typeof(DeprecatedCard));
        ModelDb.Inject(typeof(StrikeIronclad));
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(PommelStrike));
        ModelDb.Inject(typeof(MoltenEgg));
        player.AddRelicInternal(ModelDb.Relic<MoltenEgg>().ToMutable(), silent: true);

        var pickOne = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 1);
        var pickThree = new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, 3);

        // A single optional addition is still uncertain until the player takes it.
        using (var empty = new RunContext(run))
        {
            var owner = empty.GetClone(player);
            CardSelectCmdMirrors.FromChooseACardScreen(empty, [RunStateMirrors.CreateCard<Anger>(empty, owner)]);
            var optional = CardSelectCmdMirrors.FromDeckForTransformation(empty, owner, pickOne, out var determined);
            Assert.False(determined);
            Assert.IsType<Anger>(Assert.Single(optional));
        }

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var pool = MockCardPool.Create(ModelDb.Card<Anger>(), ModelDb.Card<PommelStrike>());

        // A card in a singleton pool can be selected, but filtering out its own ID leaves no replacement.
        var invalid = RunStateMirrors.CreateCard<DeprecatedCard>(context, copy);
        invalid._pool = MockCardPool.Create(ModelDb.Card<DeprecatedCard>());
        var strike = RunStateMirrors.CreateCard<StrikeIronclad>(context, copy);
        strike._pool = pool;
        var otherStrike = RunStateMirrors.CreateCard<StrikeIronclad>(context, copy);
        otherStrike._pool = pool;
        CardModel[] originals = [invalid, strike, otherStrike];
        foreach (var card in originals)
        {
            CardPileMirrors.AddInternal(context, copy.Deck, card);
        }

        CardSelectCmdMirrors.FromDeckForTransformation(context, copy, pickOne, out var isSelectionDetermined);
        Assert.False(isSelectionDetermined);
        var all = CardSelectCmdMirrors.FromDeckForTransformation(context, copy, pickThree, out isSelectionDetermined);
        Assert.True(isSelectionDetermined);
        Assert.Equal(originals, all);

        // Taking Anger allows either pick position. It can only become Pommel Strike.
        var anger = RunStateMirrors.CreateCard<Anger>(context, copy);
        anger._pool = pool;
        context.Record(new CardRewardOffered([anger]));

        var rng = new Rng(42);
        rng.Advance(1);
        var expected = rng.Clone();
        var cards = CardSelectCmdMirrors.FromDeckForTransformation(context, copy, pickThree, out isSelectionDetermined);
        Assert.False(isSelectionDetermined);
        Assert.Equal([.. originals, anger], cards);

        // The open selection screen only previews. A simulated pickup assumes both picks are confirmed.
        Assert.True(Runtime.RuntimeDeckTransformPrediction.TryCreate(originals, 2, rng, false, out var predictor));
        Assert.Empty(predictor.GetHoverTips(invalid, []));
        predictor.PreparePreview([invalid, strike]);
        Assert.Null(predictor.GetTransformation(invalid).Replacement);
        Assert.IsType<PommelStrike>(predictor.GetTransformation(strike).Replacement);

        // Copies share the same options, but each selected instance has its own pick position.
        predictor.PreparePreview([strike, otherStrike]);
        Assert.IsType<Anger>(predictor.GetTransformation(strike).Replacement);
        Assert.IsType<PommelStrike>(predictor.GetTransformation(otherStrike).Replacement);
        Assert.Equal(expected.Clone().NextUnsignedLong(), rng.Clone().NextUnsignedLong());

        DeckTransformPreview.TransformFromDeck(context, copy, 2, rng);
        expected.NextInt(2);
        expected.NextInt(2);
        Assert.Equal(expected.NextUnsignedLong(), rng.NextUnsignedLong());

        List<IHoverTip> tips = [];
        new Runtime.RunPredictionProjector(ModSettings.Default).ProjectEntry(context.RunHistory[^1], tips);
        var groups = tips.Cast<PredictionCardBundleHoverTip>().ToList();

        Assert.Equal(originals, copy.Deck.Cards);
        Assert.Equal(2, groups.Count);
        Assert.Equal([typeof(Anger), typeof(PommelStrike)], groups[0].Cards.Select(card => card.GetType()));
        Assert.IsType<PommelStrike>(Assert.Single(groups[1].Cards));
        Assert.All(groups.SelectMany(group => group.Cards), card => Assert.True(card.IsUpgraded));
    }

    [Fact]
    public void BatchTransformProjectsModifiedReplacementsInDeckOrderWithoutHoarderCopies()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Hoarder));
        ModelDb.Inject(typeof(MoltenEgg));
        ModelDb.Inject(typeof(StrikeIronclad));
        ModelDb.Inject(typeof(DefendIronclad));
        ModelDb.Inject(typeof(Anger));
        ModelDb.Inject(typeof(PommelStrike));
        run.AddModifierDebug(ModelDb.Modifier<Hoarder>().ToMutable());
        player.AddRelicInternal(ModelDb.Relic<MoltenEgg>().ToMutable(), silent: true);
        player.Deck.AddInternal(CardPreviewUtils.CreateCard(ModelDb.Card<DefendIronclad>(), player), silent: true);
        player.Deck.AddInternal(CardPreviewUtils.CreateCard(ModelDb.Card<StrikeIronclad>(), player), silent: true);

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var cards = copy.Deck.Cards;
        CardTransformation[] changes =
        [
            new(cards[1], RunStateMirrors.CreateCard<Anger>(context, copy)),
            new(cards[0], RunStateMirrors.CreateCard<PommelStrike>(context, copy))
        ];
        CardCmdMirrors.Transform(context, changes, null);

        var tips = new Runtime.RunPredictionProjector(ModSettings.Default).Project(context.RunHistory)
            .Cast<PredictionCardHoverTip>();
        Assert.Equal([typeof(PommelStrike), typeof(Anger)], cards.Select(card => card.GetType()));
        Assert.All(cards, card => Assert.True(card.IsUpgraded));
        Assert.Equal(
            cards.Select(card => (card.Id, card.IsUpgraded)),
            tips.Select(tip => (tip.Card.Id, tip.Card.IsUpgraded)));
        Assert.Equal(
            [typeof(DefendIronclad), typeof(StrikeIronclad)],
            player.Deck.Cards.Select(card => card.GetType()));
    }

    [Fact]
    public void PotionPickupRespectsSlotsAndRecordsOnlySuccessfulAcquisitionsOnTheCopy()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(BlockPotion));
        ModelDb.Inject(typeof(FirePotion));
        var block = ModelDb.Potion<BlockPotion>();
        var fire = ModelDb.Potion<FirePotion>();

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var newSlot = player.MaxPotionCount;
        PlayerCmdMirrors.GainMaxPotionCount(context, 1, copy);
        PotionCmdMirrors.TryToProcure(context, block.ToMutable(), copy, newSlot);
        var rejected = PotionCmdMirrors.TryToProcure(context, fire.ToMutable(), copy, newSlot);
        PotionCmdMirrors.TryToProcure(context, fire.ToMutable(), copy);

        Assert.False(rejected.success);
        Assert.IsType<BlockPotion>(copy.PotionSlots[newSlot]);
        Assert.IsType<FirePotion>(copy.PotionSlots[0]);
        var acquired = context.RunHistory.Select(entry => entry.Event).OfType<PotionProcured>();
        Assert.Equal([block.Id, fire.Id], acquired.Select(entry => entry.Potion.Id));
        Assert.Equal(newSlot, player.MaxPotionCount);
        Assert.Empty(player.Potions);
    }

    [Fact]
    public void NestedPickupsRecordTheirEffectsInOrderAndAffectLaterCardsOnTheCopy()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(LargeCapsule));
        ModelDb.Inject(typeof(Whetstone));
        ModelDb.Inject(typeof(ToxicEgg));
        ModelDb.Inject(typeof(IroncladCardPool));
        ModelDb.Inject(typeof(StrikeIronclad));
        ModelDb.Inject(typeof(DefendIronclad));
        var strike = ModelDb.Card<StrikeIronclad>();
        ModelDb.CardPool<IroncladCardPool>()._allCards = [strike, ModelDb.Card<DefendIronclad>()];
        player.Deck.AddInternal(CardPreviewUtils.CreateCard(strike, player), silent: true);

        // The fallback queue gives a fixed pickup order independent of both rarity rolls.
        RelicModel[] grants = [ModelDb.Relic<Whetstone>(), ModelDb.Relic<ToxicEgg>()];
        player.RelicGrabBag.Populate(grants, new Rng(1));
        foreach (var relic in grants)
        {
            player.RelicGrabBag.MoveToFallback(relic);
        }

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        RelicCmdMirrors.Obtain<LargeCapsule>(context, copy);

        // Whetstone acts before the new Strike. Toxic Egg is active when the Defend enters.
        Assert.Equal([true, false, true], copy.Deck.Cards.Select(card => card.IsUpgraded));
        var pickups = context.RunHistory
            .Select(entry => entry.Event)
            .Where(effect => effect is RelicObtained or DeckCardUpgraded);
        Assert.Collection(
            pickups,
            effect => Assert.IsType<LargeCapsule>(Assert.IsType<RelicObtained>(effect).Relic),
            effect => Assert.IsType<Whetstone>(Assert.IsType<RelicObtained>(effect).Relic),
            effect => Assert.True(Assert.IsType<DeckCardUpgraded>(effect).Snapshot.IsUpgraded),
            effect => Assert.IsType<ToxicEgg>(Assert.IsType<RelicObtained>(effect).Relic));
        Assert.Empty(player.Relics);
        Assert.False(Assert.Single(player.Deck.Cards).IsUpgraded);
    }

    [Fact]
    public void UnregisteredPickupStillObtainsTheRelicOnlyOnTheCopy()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(OldCoin));
        var canonical = ModelDb.Relic<OldCoin>();
        var offer = canonical.ToMutable();
        player.RelicGrabBag.Populate([canonical], new Rng(1));
        run.SharedRelicGrabBag.Populate([canonical], new Rng(2));

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        RelicCmdMirrors.Obtain(context, context.CopyRelicForPickup(offer), copy);

        var obtained = Assert.IsType<RelicObtained>(Assert.Single(context.RunHistory).Event);
        Assert.Same(copy, obtained.Relic.Owner);
        Assert.Contains(obtained.Relic, copy.Relics);
        Assert.False(copy.RelicGrabBag.Contains(canonical));
        Assert.False(context.RunState.SharedRelicGrabBag.Contains(canonical));
        Assert.Equal(99, copy.Gold);
        Assert.Null(context.FirstRisk);

        Assert.Null(offer.Owner);
        Assert.Empty(player.Relics);
        Assert.True(player.RelicGrabBag.Contains(canonical));
        Assert.True(run.SharedRelicGrabBag.Contains(canonical));
    }

    [Fact]
    public void RegisteredLookupExcludesOverridesResolvedByNormalDispatch()
    {
        var (run, _) = CreateRun();
        ModelDb.Inject(typeof(OldCoin));
        ModelDb.Inject(typeof(Whetstone));
        ModelDb.Inject(typeof(SilverCrucible));
        var relic = ModelDb.Relic<OldCoin>().ToMutable();
        var registry = new MethodMirrorRegistry<Action<RelicModel, RunContext>>(
            typeof(RelicModel).GetMethod(nameof(RelicModel.AfterObtained))!,
            static (_, _) => { });
        registry.Register<Whetstone>(static (Whetstone _) => { });
        registry.RegisterIgnored<SilverCrucible>();

        Assert.True(registry.TryGetRegisteredInvoker(ModelDb.Relic<Whetstone>(), out _));
        Assert.True(registry.TryGetRegisteredInvoker(ModelDb.Relic<SilverCrucible>(), out _));
        Assert.False(registry.TryGetRegisteredInvoker(relic, out _));

        using var context = new RunContext(run);
        registry.GetInvoker(relic)(relic, context);

        Assert.Equal(PredictionRiskReason.MethodNotMirrored, context.FirstRisk?.Reason);
        Assert.False(registry.TryGetRegisteredInvoker(relic, out _));
    }

    private sealed class PlayerStateModel : RunModel
    {
        public readonly Dictionary<Player, bool> Flags = [];
        public readonly Dictionary<Player, Task> Pending = [];
        public Player? PreviousPlayer;
        public IRunState? PreviousRun;
    }

    private static PlayerStateModel AddPlayerState(RunState run)
    {
        ModelDb.Inject(typeof(PlayerStateModel));
        var model = (PlayerStateModel)ModelDb.RunModel<PlayerStateModel>().MutableClone();
        model.OnRunCreated(run);
        run.RunModels = [.. run.RunModels, model];
        return model;
    }

    private static (RunState Run, Player Player) CreateRun(bool multiplayer = false)
    {
        ModelDb.Inject(typeof(Ironclad));
        ModelDb.Inject(typeof(Overgrowth));
        ModelDb.Inject(typeof(MultiplayerScalingModel));

        var player = CreatePlayer(1);
        var run = RunState.CreateForTest(
            multiplayer ? [player, CreatePlayer(2)] : [player],
            [ModelDb.Act<Overgrowth>()],
            seed: "run-context");

        return (run, player);

        static Player CreatePlayer(ulong netId) => new(
            ModelDb.Character<Ironclad>(),
            netId,
            80,
            80,
            3,
            99,
            3,
            0,
            new RelicGrabBag(),
            new UnlockState([], [], 2));
    }
}
