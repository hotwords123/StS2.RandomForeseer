using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using RandomForeseer.InCombat.Simulation;

namespace RandomForeseer.InCombat.Mirrors.Shared;

internal static class MelodyMirrors
{
    private readonly record struct MelodyWalk(HashSet<CardTag> Held, int Resets, bool ReachedPlay);

    /// <summary>Mirrors <see cref="MelodyCmd.IsFirstPlayOfMelody"/>.</summary>
    public static bool IsFirstPlayOfMelody(CombatPredictionSimulator simulator, CardPlay play, CardTag tag)
    {
        var walk = Walk(simulator, play.Player, play);
        return walk.ReachedPlay && play.Card.Tags.Contains(tag) && !walk.Held.Contains(tag);
    }

    /// <summary>Mirrors <see cref="MelodyCmd.HasMelody"/>.</summary>
    public static bool HasMelody(CombatPredictionSimulator simulator, Player player, CardTag tag) =>
        Walk(simulator, player).Held.Contains(tag);

    /// <summary>Mirrors <see cref="MelodyCmd.MelodyCount"/>.</summary>
    public static int MelodyCount(CombatPredictionSimulator simulator, Player player) =>
        Walk(simulator, player).Held.Count;

    /// <summary>Mirrors <see cref="MelodyCmd.AllMelodiesCompletion(CardPlay)"/>.</summary>
    public static int? AllMelodiesCompletion(CombatPredictionSimulator simulator, CardPlay play)
    {
        var walk = Walk(simulator, play.Player, play);
        if (walk.ReachedPlay)
        {
            walk.Held.UnionWith(play.Card.Tags.Where(MelodyCmd.IsMelodyTag));
        }

        return walk.Held.Count == 3 ? walk.Resets : null;
    }

    /// <summary>Mirrors <see cref="MelodyCmd.AllMelodiesCompletion(Player)"/>.</summary>
    public static int? AllMelodiesCompletion(CombatPredictionSimulator simulator, Player player)
    {
        var walk = Walk(simulator, player);
        return walk.Held.Count == 3 ? walk.Resets : null;
    }

    /// <summary>Mirrors <see cref="MelodyCmd.LoseAll"/>.</summary>
    public static void LoseAll(CombatPredictionSimulator simulator, Player player)
    {
        simulator.History.MelodiesLost(player);
    }

    private static MelodyWalk Walk(CombatPredictionSimulator simulator, Player player, CardPlay? stopAt = null)
    {
        HashSet<CardTag> held = [];
        var resets = 0;
        foreach (var play in PlaysAndResetsThisTurn(simulator.History, player))
        {
            if (play == null)
            {
                held.Clear();
                resets++;
            }
            else if (play == stopAt)
            {
                return new MelodyWalk(held, resets, true);
            }
            else
            {
                held.UnionWith(play.Card.Tags.Where(MelodyCmd.IsMelodyTag));
            }
        }

        return new MelodyWalk(held, resets, false);
    }

    // A null play marks a melody reset for this player.
    private static IEnumerable<CardPlay?> PlaysAndResetsThisTurn(CombatPredictionHistory history, Player player)
    {
        foreach (var entry in history.LiveEntriesThisTurn())
        {
            switch (entry)
            {
                case MelodiesLostEntry when entry.Actor == player.Creature:
                    yield return null;
                    break;

                case CardPlayStartedEntry started when started.CardPlay.Player == player:
                    yield return started.CardPlay;
                    break;
            }
        }

        foreach (var entry in history.EntriesThisTurn())
        {
            switch (entry)
            {
                case CombatPredictionMelodiesLostEntry lost when lost.Player == player:
                    yield return null;
                    break;

                case CombatPredictionCardPlayStartedEntry started when started.CardPlay.Player == player:
                    yield return started.CardPlay;
                    break;
            }
        }
    }
}
