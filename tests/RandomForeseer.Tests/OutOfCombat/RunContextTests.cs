using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Mirrors;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.OutOfCombat;

using Runtime = RandomForeseer.OutOfCombat.Runtime;

/// <summary>
/// Verifies choice identity and shared RNG progress across <see cref="RunContext"/> roots, isolated
/// <see cref="RelicCmdMirrors.Obtain(RunContext, RelicModel, Player, int)"/>, relic offers without
/// acquisition in <see cref="RewardsCmdMirrors.OfferCustom"/> and reward history order
/// through <see cref="Runtime.RunPredictionProjector"/>, unregistered overrides in
/// <see cref="MethodMirrorRegistry{TDelegate}"/> and whole-attempt fallback in <see cref="Runtime.RunPrediction"/>.
/// </summary>
/// <remarks>Uses real run and offer data without starting a network session or opening selection screens.</remarks>
[Collection(GameTestCollection.Name)]
public sealed class RunContextTests() : GameTestBase(isolateGraphSourceServices: true)
{
    [Fact]
    public void MerchantEntryContinuesTheShopStreamUsedByExternalOptions()
    {
        var (run, player) = CreateRun();
        var entry = new MerchantCardEntry(player, [], CardType.Attack);
        var inventory = new MerchantInventory(player, [entry], [], [], [], null, []);
        var shops = player.PlayerRng.Shops;
        var options = CardCreationOptions.ForNonCombatWithDefaultOdds([]).WithRngOverride(shops);
        var expected = shops.Clone();
        var first = expected.NextUnsignedLong();

        var success = Runtime.RunPrediction.TryWithRuntime(
            run,
            "merchant_restock",
            "copy_inventory",
            context =>
            {
                context.CopyCardCreationOptions(options).RngOverride!.NextUnsignedLong();
                context.CopyMerchantInventory(inventory);
                return context.GetClone(entry).Player.PlayerRng.Shops.NextUnsignedLong();
            },
            out var result);

        Assert.True(success);
        Assert.Equal(expected.NextUnsignedLong(), result);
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
    public void ExtraCardRewardSharesItsOverrideWithTheCopiedEventStream()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(BattlewornDummyEventV1Encounter));
        var room = new CombatRoom(ModelDb.Encounter<BattlewornDummyEventV1Encounter>().ToMutable(), run);
        run._currentRooms.Add(room);

        var rng = new Rng(42);
        var options = CardCreationOptions.ForNonCombatWithDefaultOdds([]).WithRngOverride(rng);
        // Only the service reference matters. Opening a network session would require platform services.
        var sync = (PlayerChoiceSynchronizer)RuntimeHelpers.GetUninitializedObject(typeof(PlayerChoiceSynchronizer));
        var reward = new CardReward(options, 3, player, sync, new CardSelectorStack(run));
        room.AddExtraReward(player, reward);

        using var context = new RunContext(run);
        var copied = context.CopyCardReward(reward);
        var expected = new Rng(42);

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
            [context.CreateCard<Anger>(copy)],
            CardCreationSource.Other,
            copy,
            CardCreationOptions.ForNonCombatWithDefaultOdds([]));
        var page = RewardsCmdMirrors.OfferCustom(context, copy, [Generate(), preset, Generate()]).Cast<CardReward>();

        Assert.Equal([true, true, false], page.Select(reward => Assert.Single(reward.Cards).IsUpgraded));
        Assert.Equal(2, crucible.DisplayAmount);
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
            RewardsCmdMirrors.OfferCustom(context, copy, [reward]);
        }

        using (context.BeginAction(source, PredictionActionKind.EventOption))
        {
            Offer(ModelDb.Card<Anger>());
        }
        Offer(ModelDb.Card<PommelStrike>());

        Assert.Same(source, context.History[0].Trace?.Source);
        Assert.Null(context.History[1].Trace);

        var bundles = Runtime.RunPredictionProjector.Project(context.History).Cast<PredictionCardBundleHoverTip>();
        Assert.Equal(
            [typeof(Anger), typeof(PommelStrike)],
            bundles.Select(bundle => Assert.Single(bundle.Cards).GetType()));
    }

    [Fact]
    public void RelicOffersAdvanceOnlyTheCopiedBagsWithoutGrantingRelics()
    {
        var (run, player) = CreateRun();
        ModelDb.Inject(typeof(Anchor));
        ModelDb.Inject(typeof(OldCoin));
        var coin = ModelDb.Relic<OldCoin>();
        player.RelicGrabBag.Populate([coin], new Rng(1));
        run.SharedRelicGrabBag.Populate([coin], new Rng(2));

        using var context = new RunContext(run);
        var copy = context.GetClone(player);
        var preset = RelicRewardMirrors.Create(ModelDb.Relic<Anchor>().ToMutable(), copy);
        var drawn = RelicRewardMirrors.Create(coin.Rarity, copy);
        var expected = copy.PlayerRng.Rewards.Clone();

        RewardsCmdMirrors.OfferCustom(context, copy, [preset, drawn]);

        var offers = context.History.Select(entry => Assert.IsType<RelicRewardOffered>(entry.Event));
        Assert.Equal([typeof(Anchor), typeof(OldCoin)], offers.Select(offer => offer.Relic.GetType()));
        Assert.Equal(expected.NextUnsignedLong(), copy.PlayerRng.Rewards.NextUnsignedLong());
        Assert.Empty(copy.Relics);
        Assert.False(copy.RelicGrabBag.Contains(coin));
        Assert.False(context.RunState.SharedRelicGrabBag.Contains(coin));
        Assert.True(player.RelicGrabBag.Contains(coin));
        Assert.True(run.SharedRelicGrabBag.Contains(coin));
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

        var obtained = Assert.IsType<RelicObtained>(Assert.Single(context.History).Event);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletedPredictionsSurviveRisksButExceptionsTriggerFallback(bool throws)
    {
        var (run, player) = CreateRun();
        var success = Runtime.RunPrediction.TryWithRuntime(
            run,
            "test",
            "fallback",
            context =>
            {
                var copy = context.GetClone(player);
                copy.Gold = 0;
                if (throws)
                {
                    throw new InvalidOperationException("Prediction failed.");
                }

                context.RecordRisk(PredictionRiskReason.MethodNotMirrored, null);
                return copy;
            },
            out var result);

        Assert.Equal(!throws, success);
        Assert.Equal(throws ? null : 0, result?.Gold);
        Assert.Equal(99, player.Gold);
    }

    private static (RunState Run, Player Player) CreateRun()
    {
        ModelDb.Inject(typeof(Ironclad));
        ModelDb.Inject(typeof(Overgrowth));
        ModelDb.Inject(typeof(MultiplayerScalingModel));

        var player = new Player(
            ModelDb.Character<Ironclad>(),
            1,
            80,
            80,
            3,
            99,
            3,
            0,
            new RelicGrabBag(),
            new UnlockState([], [], 2));
        var run = RunState.CreateForTest([player], [ModelDb.Act<Overgrowth>()], seed: "run-context");

        return (run, player);
    }
}
