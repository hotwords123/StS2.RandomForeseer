using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Combat;

/// <summary>
/// Checks that repeated <see cref="CombatPredictionSession"/> requests preserve source piles and RNG,
/// and that damage is recorded with its side and phase in resolution order.
/// </summary>
[Collection(GameTestCollection.Name)]
public sealed class PredictionEntryBaselineTests : GameTestBase
{
    [Fact]
    public void RepeatedShufflePreviewsPreserveSourcePilesAndRng()
    {
        using var combat = new TestCombat();
        var cards = Enumerable.Range(0, 4)
            .Select(_ => combat.ArrangeCard<StrikeIronclad>(pile: PileType.Discard))
            .ToArray();
        var sourceRng = combat.Source.RunState.Rng.Shuffle;
        var counter = sourceRng._counter;

        var first = PreviewShuffle();
        Assert.Equal(Enumerable.Range(0, cards.Length), first.Select(card => Array.IndexOf(cards, card)).Order());
        Assert.Equal(first, PreviewShuffle());
        Assert.Empty(combat.Player.PlayerCombatState!.DrawPile.Cards);
        Assert.Equal(cards, combat.Player.PlayerCombatState.DiscardPile.Cards);
        Assert.Equal(counter, sourceRng._counter);

        CardModel[] PreviewShuffle()
        {
            using var session = new CombatPredictionSession(combat.Source, ModSettings.Default);
            session.Simulator.Shuffle(combat.Player);
            return session.Simulator.State.GetPlayerCombatState(combat.Player).DrawPile.Cards
                .Select(card => card.Original).ToArray();
        }
    }

    [Fact]
    public void EndTurnRecordsHandDamageThenPoisonThenEnemyHitsWithoutChangingLiveHp()
    {
        using var combat = new TestCombat();
        var move = new MoveState("HITS", _ => Task.CompletedTask, new MultiAttackIntent(3, 2));
        TestCombat.SetBackingField(combat.Enemy.Monster!, nameof(MonsterModel.NextMove), move);
        combat.ArrangeCard<Burn>();
        combat.ArrangePower<PoisonPower>(combat.Enemy, 2);
        combat.BeginPrediction();

        combat.Simulator.SimulateEndPlayerTurn();
        combat.Simulator.SimulateEnemyTurn(combat.Player);

        var player = combat.Player.Creature;
        var hits = combat.Simulator.History.OfType<CombatPredictionDamageReceivedEntry>()
            .Where(entry => entry.Receiver == player || entry.Receiver == combat.Enemy);
        Assert.Equal([
            (CombatSide.Player, CombatPredictionPhase.TurnEnd),
            (CombatSide.Enemy, CombatPredictionPhase.TurnStart),
            (CombatSide.Enemy, CombatPredictionPhase.Action),
            (CombatSide.Enemy, CombatPredictionPhase.Action)
        ], hits.Select(hit => (hit.CurrentSide, hit.CurrentPhase)));
        Assert.Equal(92, combat.Simulator.State.GetCreature(player).CurrentHp);
        Assert.Equal(100, player.CurrentHp);
    }
}
