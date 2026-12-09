using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Simulation;

internal sealed partial class CombatPredictionState
{
    private const int EstimatedListenersPerPlayer = 50;

    /// <summary>Mirrors <see cref="IRunState.IterateHookListeners"/> with a child combat.</summary>
    public IEnumerable<AbstractModel> IterateRunHookListeners()
    {
        var runState = CombatState.RunState;
        var players = runState.Players;
        List<AbstractModel> snapshot = new(players.Count * EstimatedListenersPerPlayer);
        foreach (var player in players)
        {
            if (!player.IsActiveForHooks)
            {
                continue;
            }

            foreach (var card in player.Deck.Cards)
            {
                snapshot.Add(card);
                if (card.Enchantment is { } enchantment)
                {
                    snapshot.Add(enchantment);
                }
            }
        }

        foreach (var listener in snapshot)
        {
            if (RunState.Contains(listener))
            {
                yield return listener;
            }
        }

        if (runState is RunState run)
        {
            foreach (var listener in ModHelper.IterateAllRunStateSubscribers(run))
            {
                yield return listener;
            }
        }

        // The combat snapshot is taken after the run callbacks and subscribers have finished.
        foreach (var listener in IterateHookListeners())
        {
            yield return listener;
        }
    }

    /// <summary>Mirrors <see cref="CombatState.IterateHookListeners"/>.</summary>
    public IEnumerable<AbstractModel> IterateHookListeners()
    {
        var creatures = Creatures;
        var playerCount = creatures.Count(creature => creature.IsPlayer);
        List<CombatListener> snapshot = new(playerCount * EstimatedListenersPerPlayer);
        foreach (var creature in creatures)
        {
            AddModels(snapshot, GetPowers(creature));
            if (creature.Player is { IsActiveForHooks: true } player)
            {
                AddPlayerCombatListeners(player, snapshot);
            }
            else if (creature.Monster is { } monster)
            {
                snapshot.Add(new CombatListener(monster));
            }
        }

        AddModels(snapshot, CombatState.Modifiers);
        AddModels(snapshot, CombatState.BadgeModels);
        AddModels(snapshot, CombatState.RunModels);
        if (CombatState.Dominion is { } dominion)
        {
            snapshot.Add(new CombatListener(dominion));
        }

        // Membership and order are snapshotted. Recheck removal and ownership before each callback.
        foreach (var listener in snapshot)
        {
            if (ContainsListener(listener))
            {
                yield return listener.Model;
            }
        }

        foreach (var listener in ModHelper.IterateAllCombatStateSubscribers(CombatState))
        {
            yield return listener;
        }
    }

    private void AddPlayerCombatListeners(Player player, List<CombatListener> snapshot)
    {
        AddModels(snapshot, player.Relics.Where(relic => !relic.IsMelted));
        AddModels(snapshot, GetPotions(player));
        if (player.PlayerCombatState is null)
        {
            return;
        }

        var playerState = GetPlayerCombatState(player);
        AddModels(snapshot, playerState.OrbQueue.Orbs);
        foreach (var card in playerState.AllCards)
        {
            snapshot.Add(new CombatListener(card.Original, card));
            if (card.Preview.Affliction is { } affliction)
            {
                snapshot.Add(new CombatListener(affliction, card));
            }

            if (card.Preview.Enchantment is { } enchantment)
            {
                snapshot.Add(new CombatListener(enchantment, card));
            }
        }
    }

    private static void AddModels(List<CombatListener> snapshot, IEnumerable<AbstractModel> models)
    {
        foreach (var model in models)
        {
            snapshot.Add(new CombatListener(model));
        }
    }

    /// <summary>Mirrors <see cref="CombatState.Contains(AbstractModel)"/>.</summary>
    private bool ContainsListener(CombatListener listener)
    {
        return listener.Model switch
        {
            PotionModel potion => GetPotions(potion.Owner).Contains(potion) && CombatState.Contains(potion),
            CardModel => IsCardPresent(listener.Card!),
            AfflictionModel affliction => affliction.HasCard && !_removedAfflictions.Contains(affliction) &&
                                          IsCardPresent(listener.Card!),
            EnchantmentModel enchantment => enchantment.HasCard && IsCardPresent(listener.Card!),
            PowerModel power when _removedCreatures.Contains(power.Owner) => false,
            MonsterModel monster when _removedCreatures.Contains(monster.Creature) => false,
            _ => CombatState.Contains(listener.Model)
        };

        static bool IsCardPresent(PredictedCard card) =>
            card.Preview is { HasBeenRemovedFromState: false, Owner.IsActiveForHooks: true };
    }

    private readonly record struct CombatListener(AbstractModel Model, PredictedCard? Card = null);
}
