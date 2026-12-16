using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors;
using RandomForeseer.InCombat.Mirrors.Cards;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    private Creature? _actingEnemy;

    /// <summary>
    /// Mirrors <see cref="CombatManager.EndPlayerTurnPhaseOneInternal()"/> and
    /// <see cref="CombatManager.EndPlayerTurnPhaseTwoInternal()"/> for the players ending their turn.
    /// </summary>
    public void SimulateEndPlayerTurn()
    {
        State.CurrentPhase = CombatPredictionPhase.TurnEnd;
        var playersEndingTurn = CombatManager.Instance.PlayersTakingExtraTurn switch
        {
            { Count: > 0 } extraTurnPlayers => extraTurnPlayers,
            _ => State.CombatState.Players
        };

        SimulateEndPlayerTurnPhaseOne(playersEndingTurn);

        if (!IsInProgress)
        {
            return;
        }

        SimulateEndPlayerTurnPhaseTwo(playersEndingTurn);
    }

    /// <summary>
    /// Simulates the transition from the end of the player turn through resolution of the enemies' current attack intents.
    /// </summary>
    /// <param name="localPlayer">The player viewing the preview. Teammates are assumed to pass any extra turns.</param>
    public void SimulateEnemyTurn(Player localPlayer)
    {
        // CombatManager.AfterAllPlayersReadyToBeginEnemyTurn checks the active side.
        // CombatManager.SwitchFromPlayerToEnemySide then checks extra turns.
        if (!IsInProgress || State.CurrentSide != CombatSide.Player ||
            HookMirrors.ShouldTakeExtraTurn(this, localPlayer))
        {
            return;
        }

        // CombatManager.SwitchSides switches the active side and resets existing monsters' SpawnedThisTurn.
        State.CurrentSide = CombatSide.Enemy;
        State.CurrentPhase = CombatPredictionPhase.TurnStart;
        foreach (var player in State.Players)
        {
            if (player.PlayerCombatState is not null)
            {
                State.GetPlayerCombatState(player).Phase = PlayerTurnPhase.None;
            }
        }

        // Creature.BeforeTurnStart snapshots AmountOnTurnStart, which is only used for player turns in vanilla.

        var participants = State.Enemies;
        HookMirrors.BeforeSideTurnStart(this, participants);

        // Creature.AfterTurnStart clears each participant's block without a block-broken event.
        foreach (var enemy in participants)
        {
            if (HookMirrors.ShouldClearBlock(this, enemy, out _))
            {
                var creature = State.GetCreature(enemy);
                creature.LoseBlock(creature.Block);
            }
        }

        // AfterPreventingBlockClear and AfterBlockCleared only affect player owners in vanilla.
        HookMirrors.AfterSideTurnStart(this, participants);
        CheckWinCondition();
        if (!IsInProgress)
        {
            return;
        }

        // CombatManager.ExecuteEnemyTurn snapshots the order, checks membership at each action,
        // and checks victory after Creature.TakeTurn. The preview ends after the last move, before EndEnemyTurn.
        State.CurrentPhase = CombatPredictionPhase.Action;
        foreach (var enemy in State.Enemies.Where(State.ContainsCreature))
        {
            if (enemy.Monster is not { } monster)
            {
                Entry.Logger.Warn($"Enemy {enemy.LogName} has no monster model; skipping attack simulation.");
                continue;
            }

            SimulateMonsterMove(monster);
            CheckWinCondition();
            if (!IsInProgress)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Mirrors the prediction-relevant parts of <see cref="CombatManager.EndPlayerTurnPhaseOneInternal()"/>.
    /// </summary>
    private void SimulateEndPlayerTurnPhaseOne(IReadOnlyList<Player> playersEndingTurn)
    {
        foreach (var player in playersEndingTurn)
        {
            State.GetPlayerCombatState(player).Phase = PlayerTurnPhase.AutoPostPlay;
            HookMirrors.AfterAutoPostPlayPhaseEntered(this, player);
        }

        foreach (var player in playersEndingTurn)
        {
            State.GetPlayerCombatState(player).Phase = PlayerTurnPhase.End;
        }

        HookMirrors.BeforeSideTurnEnd(
            this,
            State.CombatState.CurrentSide,
            [.. playersEndingTurn.Select(static player => player.Creature)]);

        if (CheckWinCondition())
        {
            return;
        }

        foreach (var player in playersEndingTurn)
        {
            DoTurnEnd(player);
        }

        if (CheckWinCondition())
        {
            return;
        }

        foreach (var player in playersEndingTurn)
        {
            HookMirrors.BeforeFlush(this, player);
        }

        // Vanilla checks for combat end after the BeforeFlush callbacks before phase two begins.
        CheckWinCondition();
    }

    /// <summary>
    /// Mirrors the prediction-relevant parts of <see cref="CombatManager.EndPlayerTurnPhaseTwoInternal()"/>.
    /// </summary>
    private void SimulateEndPlayerTurnPhaseTwo(IReadOnlyList<Player> playersEndingTurn)
    {
        foreach (var player in playersEndingTurn)
        {
            FlushPlayerHand(player);
        }

        HookMirrors.AfterSideTurnEnd(
            this,
            State.CombatState.CurrentSide,
            [.. playersEndingTurn.Select(static player => player.Creature)]);
    }

    /// <summary>
    /// Mirrors the prediction-relevant parts of <see cref="CombatManager.FlushPlayerHand"/>.
    /// </summary>
    private void FlushPlayerHand(Player player)
    {
        if (!State.GetCreature(player.Creature).IsAlive || player.PlayerCombatState is null)
        {
            return;
        }

        var playerState = State.GetPlayerCombatState(player);
        var shouldFlush = HookMirrors.ShouldFlush(this, player);
        List<PredictedCard> cardsToFlush = [];
        List<PredictedCard> cardsToRetain = [];

        foreach (var card in playerState.Hand.Cards.ToList())
        {
            if (!shouldFlush ||
                card.GetKeywords(this).Contains(CardKeyword.Retain) ||
                card.Preview._hasSingleTurnRetain)
            {
                cardsToRetain.Add(card);
            }
            else
            {
                cardsToFlush.Add(card);
            }
        }

        if (cardsToFlush.Count > 0)
        {
            AddToPile(cardsToFlush, playerState.DiscardPile);
        }

        HookMirrors.AfterFlush(this, player, cardsToFlush, cardsToRetain);
        // Skip EndOfTurnCleanup to avoid cloning every combat card on each prediction refresh.
        // Rare deferred-draw chains can retain turn-local costs/flags; see docs/hooks/turn-end-hooks.md.
    }

    /// <summary>
    /// Mirrors the prediction-relevant parts of <see cref="CombatManager.DoTurnEnd"/>.
    /// </summary>
    private void DoTurnEnd(Player player)
    {
        var playerState = State.GetPlayerCombatState(player);
        playerState.OrbQueue.BeforeTurnEnd(this);

        if (IsOverOrEnding)
        {
            return;
        }

        List<PredictedCard> turnEndCards = [];
        List<PredictedCard> etherealCards = [];

        foreach (var card in playerState.Hand.Cards)
        {
            if (card.Preview.HasTurnEndInHandEffect)
            {
                turnEndCards.Add(card);
            }
            else if (card.GetKeywords(this).Contains(CardKeyword.Ethereal) &&
                     HookMirrors.ShouldEtherealTrigger(this, card.Preview))
            {
                etherealCards.Add(card);
            }
        }

        foreach (var card in etherealCards)
        {
            Exhaust(card, causedByEthereal: true);
        }

        DoTurnEndCards(turnEndCards);
    }

    /// <summary>
    /// Mirrors the prediction-relevant parts of <see cref="CombatManager.DoTurnEndCards"/>.
    /// </summary>
    private void DoTurnEndCards(IEnumerable<PredictedCard> cards)
    {
        foreach (var card in cards)
        {
            if (card.Preview.HasBeenRemovedFromState)
            {
                continue;
            }

            AddToPile(card, PileType.Play);
            CardOnTurnEndInHandMirrors.Invoke(this, card);

            // Vanilla does not check Hook.ShouldEtherealTrigger here, so we keep the same behavior.
            if (card.GetKeywords(this).Contains(CardKeyword.Ethereal))
            {
                Exhaust(card, causedByEthereal: true);
            }
            else
            {
                AddToPile(card, PileType.Discard);
            }
        }
    }

    /// <summary>
    /// Mirrors <see cref="MonsterModel.PerformMove"/> for attack damage and post-move creature removal.
    /// </summary>
    private void SimulateMonsterMove(MonsterModel monster)
    {
        using var _ = PushActionSource(monster, PredictionActionKind.MonsterAttack);

        var enemy = monster.Creature;
        _actingEnemy = enemy;
        try
        {
            // MonsterModel.PerformMove calls MoveState.PerformMove. Infer the attack commands from the current
            // intents here.
            var creatureState = State.GetCreature(enemy);
            var attackIntents = monster.NextMove.Intents.OfType<AttackIntent>();
            if (creatureState.NextMoveIsStunned)
            {
                creatureState.NextMoveIsStunned = false;
                if (creatureState.IsAlive && attackIntents.Any())
                {
                    foreach (var target in State.PlayerCreatures.Where(target => State.GetCreature(target).IsAlive))
                    {
                        History.AttackSkippedByStun(target);
                    }
                }

                attackIntents = [];
            }

            foreach (var intent in attackIntents)
            {
                if (intent.DamageCalc is not { } damageCalc)
                {
                    Entry.Logger.Warn($"Enemy {enemy.LogName} has no DamageCalc for intent {intent.IntentTitle}");
                    History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
                    continue;
                }

                DamageCmd.Attack(damageCalc())
                    .WithHitCount(intent.Repeats)
                    .FromMonster(monster)
                    .Simulate(this);

                if (intent is DeathBlowIntent && State.GetCreature(enemy).IsAlive)
                {
                    Kill(enemy);
                }
            }
        }
        finally
        {
            _actingEnemy = null;
        }

        if (State.GetCreature(enemy).IsDead)
        {
            if (HookMirrors.ShouldCreatureBeRemovedFromCombatAfterDeath(this, enemy))
            {
                State.RemoveCreature(enemy);
            }

            RemoveAllPowersAfterDeath(enemy);
        }
    }
}
