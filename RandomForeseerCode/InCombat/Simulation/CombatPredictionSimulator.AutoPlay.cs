using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Extensions;
using RandomForeseer.InCombat.Mirrors;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionSimulator
{
    /// <summary>
    /// Mirrors <see cref="CardCmd.AutoPlay"/>.
    /// </summary>
    public void AutoPlay(
        PredictedCard card,
        Creature? target = null,
        AutoPlayType type = AutoPlayType.Default,
        bool skipXCapture = false)
    {
        if (IsOverOrEnding || State.GetCreature(card.Preview.Owner.Creature).IsDead)
        {
            return;
        }

        if (card.GetKeywords(this).Contains(CardKeyword.Unplayable) ||
            !HookMirrors.ShouldPlay(this, card, out _, type) ||
            !TryResolveAutoPlayTarget(card, ref target))
        {
            MoveToResultPileWithoutPlaying(card);
            return;
        }

        if (OmitChainedAutoPlay && _trace.Current?.FindOriginatingAction() != null)
        {
            History.RecordRisk(PredictionRiskReason.ChainedCardEffectOmitted);
            MoveToResultPileWithoutPlaying(card);
            return;
        }

        if (card.GetPile(State) is null)
        {
            AddToPile(card, PileType.Play);
        }

        // TODO: Dispatch Hook.BeforeCardAutoPlayed
        OnPlayWrapper(card, target, isAutoPlay: true, skipXCapture, out _);
    }

    /// <summary>
    /// Mirrors <see cref="CardPileCmd.AutoPlayFromDrawPile(PlayerChoiceContext, Player, int, CardPilePosition, bool, Action{CardModel})"/>.
    /// </summary>
    public void AutoPlayFromDrawPile(
        Player player,
        int count,
        CardPilePosition position,
        bool forceExhaust = false,
        Action<PredictedCard>? cardModification = null)
    {
        if (IsOverOrEnding)
        {
            return;
        }

        foreach (var card in MoveCardsForAutoPlay(player, count, position, cardModification))
        {
            if (State.GetCreature(card.Preview.Owner.Creature).IsDead)
            {
                break;
            }

            card.MutablePreview.ExhaustOnNextPlay = forceExhaust;
            // Earlier plays can still modify cards waiting in the play pile.
            History.AutoPlayFromDrawPile(card);
            AutoPlay(card);
        }
    }

    // Mirrors CardPileCmd.AutoPlayFromDrawPile until the card is moved to the play pile.
    private IReadOnlyList<PredictedCard> MoveCardsForAutoPlay(
        Player player,
        int count,
        CardPilePosition position,
        Action<PredictedCard>? cardModification)
    {
        var cards = new List<PredictedCard>(count);
        var playerCombatState = State.GetPlayerCombatState(player);
        var drawPile = playerCombatState.DrawPile;

        for (var i = 0; i < count; i++)
        {
            ShuffleIfNecessary(player);
            var card = position switch
            {
                CardPilePosition.Top => drawPile.TopCard,
                CardPilePosition.Bottom => drawPile.BottomCard,
                CardPilePosition.Random => Rng.CombatCardSelection.NextItem(drawPile.Cards),
                _ => null
            };

            if (card is null)
            {
                break;
            }

            cardModification?.Invoke(card);
            cards.Add(card);
            AddToPile(card, playerCombatState.PlayPile);
        }

        return cards;
    }

    // Mirrors the logic in CardCmd.AutoPlay for resolving a target when none is provided.
    private bool TryResolveAutoPlayTarget(PredictedCard card, ref Creature? target)
    {
        if (target != null)
        {
            return true;
        }

        var preview = card.Preview;
        var candidates = preview.TargetType switch
        {
            TargetType.AnyEnemy => State.HittableEnemies,
            TargetType.AnyAlly =>
            [
                .. State.Allies.Where(ally =>
                    ally.IsPlayer && ally != preview.Owner.Creature && State.GetCreature(ally).IsAlive)
            ],
            _ => null
        };
        if (candidates == null)
        {
            return true;
        }

        // Targeting precedes OnPlayWrapper, so the current trace still belongs to the caller.
        target = SelectRandomTarget(candidates, preview);
        return target != null;
    }
}
