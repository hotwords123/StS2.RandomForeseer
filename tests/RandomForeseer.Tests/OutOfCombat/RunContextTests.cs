using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using RandomForeseer.Common;
using RandomForeseer.OutOfCombat;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.OutOfCombat;

/// <summary>
/// Verifies shared progress across <see cref="RunContext"/> roots and whole-attempt fallback in
/// <see cref="RunPrediction"/>.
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

        var success = RunPrediction.TryWithRuntime(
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompletedPredictionsSurviveRisksButExceptionsTriggerFallback(bool throws)
    {
        var (run, player) = CreateRun();
        var success = RunPrediction.TryWithRuntime(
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
