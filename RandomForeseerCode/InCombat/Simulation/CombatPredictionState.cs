using System.Collections.Immutable;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Simulation;

internal sealed class CombatPredictionState(CombatPredictionSimulator simulator, ICombatState combatState)
{
    public ICombatState CombatState { get; } = combatState;

    public CombatSide CurrentSide { get; set; } = combatState.CurrentSide;

    private readonly Dictionary<Creature, SimCreatureState> _creatures = [];

    private readonly HashSet<Creature> _removedCreatures = [];

    private readonly Dictionary<PowerModel, int> _powerAmounts = [];

    private readonly Dictionary<Creature, List<PowerModel>> _addedPowers = [];

    private ImmutableHashSet<PowerModel> _removedPowers = ImmutableHashSet<PowerModel>.Empty;

    private readonly Dictionary<Player, SimPlayerCombatState> _playerCombatStates = [];

    public IReadOnlyList<Creature> Allies => [.. ExcludeRemoved(CombatState.Allies)];

    public IReadOnlyList<Creature> Enemies => [.. ExcludeRemoved(CombatState.Enemies)];

    public IReadOnlyList<Creature> Creatures => [.. ExcludeRemoved(CombatState.Creatures)];

    public IReadOnlyList<Creature> PlayerCreatures => [.. ExcludeRemoved(CombatState.PlayerCreatures)];

    public IReadOnlyList<Player> Players => CombatState.Players;

    public IReadOnlyList<Creature> HittableEnemies =>
        [.. ExcludeRemoved(CombatState.Enemies).Where(enemy => GetCreature(enemy).IsHittable)];

    public SimCreatureState GetCreature(Creature creature)
    {
        if (!_creatures.TryGetValue(creature, out var state))
        {
            state = new SimCreatureState(simulator, creature);
            _creatures.Add(creature, state);
        }

        return state;
    }

    public IReadOnlyList<Creature> GetOpponentsOf(Creature creature) =>
        [.. ExcludeRemoved(CombatState.GetOpponentsOf(creature))];

    public IReadOnlyList<Creature> GetTeammatesOf(Creature creature) =>
        [.. ExcludeRemoved(CombatState.GetTeammatesOf(creature))];

    public IReadOnlyList<Creature> GetCreaturesOnSide(CombatSide side) =>
        [.. ExcludeRemoved(CombatState.GetCreaturesOnSide(side))];

    /// <summary>Mirrors <see cref="Creature.Powers"/>.</summary>
    public IEnumerable<PowerModel> GetPowers(Creature owner)
    {
        var powers = _addedPowers.TryGetValue(owner, out var added)
            ? owner.Powers.Concat(added)
            : owner.Powers;
        return powers.Where(power => !_removedPowers.Contains(power));
    }

    /// <summary>Mirrors <see cref="PowerModel.ApplyInternal"/> for a prediction-owned instance.</summary>
    public void AttachPower(PowerModel power, Creature owner, int amount)
    {
        power.Owner = owner;
        if (!_addedPowers.TryGetValue(owner, out var added))
        {
            added = [];
            _addedPowers.Add(owner, added);
        }

        added.Add(power);
        SetPowerAmount(power, amount);
    }

    /// <summary>Mirrors <see cref="Creature.GetPowerInstances{T}()"/>.</summary>
    public IEnumerable<T> GetPowerInstances<T>(Creature owner) where T : PowerModel =>
        GetPowers(owner).OfType<T>();

    /// <summary>Mirrors <see cref="Creature.GetPower{T}()"/>.</summary>
    public T? GetPower<T>(Creature owner) where T : PowerModel =>
        GetPowerInstances<T>(owner).FirstOrDefault();

    /// <summary>Mirrors <see cref="Creature.HasPower{T}()"/>.</summary>
    public bool HasPower<T>(Creature owner) where T : PowerModel => GetPower<T>(owner) is not null;

    /// <summary>Mirrors <see cref="Creature.GetPowerAmount{T}()"/>.</summary>
    public int GetPowerAmount<T>(Creature owner) where T : PowerModel =>
        GetPower<T>(owner) is { } power ? GetPowerAmount(power) : 0;

    /// <summary>Mirrors <see cref="PowerModel.Amount"/>.</summary>
    public int GetPowerAmount(PowerModel power)
    {
        if (!_powerAmounts.TryGetValue(power, out var amount))
        {
            amount = power.Amount;
            _powerAmounts.Add(power, amount);
        }

        return amount;
    }

    /// <summary>Mirrors <see cref="PowerModel.SetAmount(int, bool)"/>.</summary>
    public void SetPowerAmount(PowerModel power, int amount)
    {
        _powerAmounts[power] = Math.Clamp(amount, -999_999_999, 999_999_999);
    }

    public bool MarkPowerRemoved(PowerModel power)
    {
        // Keep _addedPowers in attachment order. The removal marker hides the instance from
        // later queries and prevents a second AfterRemoved if a callback still holds it.
        if (_removedPowers.Contains(power))
        {
            return false;
        }

        _removedPowers = _removedPowers.Add(power);
        return true;
    }

    public IEnumerable<AbstractModel> IterateHookListeners() =>
        FilterHookListeners(CombatState.IterateHookListeners());

    public IEnumerable<AbstractModel> IterateRunHookListeners() =>
        FilterHookListeners(CombatState.RunState.IterateHookListeners(CombatState));

    public SimPlayerCombatState GetPlayerCombatState(Player player)
    {
        if (!_playerCombatStates.TryGetValue(player, out var state))
        {
            var liveState = player.PlayerCombatState
                ?? throw new InvalidOperationException($"Player {player.Creature.Name} has no combat state to simulate.");
            state = new SimPlayerCombatState(liveState);
            _playerCombatStates.Add(player, state);
        }

        return state;
    }

    public void RemoveCreature(Creature creature)
    {
        if (Creatures.Contains(creature))
        {
            _removedCreatures.Add(creature);
        }
    }

    public bool ContainsCreature(Creature creature)
    {
        return CombatState.ContainsCreature(creature) && !_removedCreatures.Contains(creature);
    }

    public PredictedCard? FindCard(CardModel card)
    {
        return GetPlayerCombatState(card.Owner).FindCard(card);
    }

    private IEnumerable<Creature> ExcludeRemoved(IEnumerable<Creature> creatures)
    {
        return creatures.Where(creature => !_removedCreatures.Contains(creature));
    }

    private IEnumerable<AbstractModel> FilterHookListeners(IEnumerable<AbstractModel> listeners)
    {
        // CombatState snapshots the power list per pass, then checks owner membership before each callback.
        var removedBeforePass = _removedPowers;
        return listeners.Where(listener => listener switch
        {
            PowerModel power => !removedBeforePass.Contains(power) && !_removedCreatures.Contains(power.Owner),
            MonsterModel monster => !_removedCreatures.Contains(monster.Creature),
            _ => true
        });
    }
}
