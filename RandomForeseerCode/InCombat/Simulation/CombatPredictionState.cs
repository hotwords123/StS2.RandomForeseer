using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using RandomForeseer.Common;

namespace RandomForeseer.InCombat.Simulation;

internal enum CombatPredictionPhase
{
    TurnStart,
    Action,
    TurnEnd
}

internal sealed partial class CombatPredictionState(CombatPredictionSimulator simulator, CombatState combatState)
{
    public CombatState CombatState { get; } = combatState;

    public CombatSide CurrentSide { get; set; } = combatState.CurrentSide;

    public CombatPredictionPhase CurrentPhase { get; set; } = CombatPredictionPhase.Action;

    private readonly Dictionary<Creature, SimCreatureState> _creatures = [];

    private readonly HashSet<Creature> _removedCreatures = [];

    private readonly Dictionary<PowerModel, int> _powerAmounts = [];

    private readonly Dictionary<Creature, List<PowerModel>> _addedPowers = [];

    private readonly HashSet<PowerModel> _removedPowers = [];

    private readonly HashSet<AfflictionModel> _removedAfflictions = [];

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

    /// <summary>Gets the player's existing Osty and its prediction state, including when Osty is dead.</summary>
    public SimCreatureState? GetOsty(Player player)
    {
        var osty = CombatState.Allies.FirstOrDefault(creature =>
            creature.Monster is Osty && creature.PetOwner == player && !_removedCreatures.Contains(creature));
        return osty is null ? null : GetCreature(osty);
    }

    public IReadOnlyList<Creature> GetOpponentsOf(Creature creature) =>
        [.. ExcludeRemoved(CombatState.GetOpponentsOf(creature))];

    public IReadOnlyList<Creature> GetTeammatesOf(Creature creature) =>
        [.. ExcludeRemoved(CombatState.GetTeammatesOf(creature))];

    /// <summary>Returns living player creatures on the source's side in combat order.</summary>
    /// <remarks>Team membership is captured on entry. Each creature's life is checked during enumeration.</remarks>
    public IEnumerable<Creature> GetLivingPlayerTeammates(Creature source, bool includeSelf) =>
        GetTeammatesOf(source).Where(creature =>
            creature.IsPlayer && (includeSelf || creature != source) && GetCreature(creature).IsAlive);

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
    public int AttachPower(PowerModel power, Creature owner, int amount)
    {
        power.Owner = owner;
        if (!_addedPowers.TryGetValue(owner, out var added))
        {
            added = [];
            _addedPowers.Add(owner, added);
        }

        added.Add(power);
        return SetPowerAmount(power, amount);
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
    public int SetPowerAmount(PowerModel power, int amount)
    {
        amount = Math.Clamp(amount, -Really.bigNumber, Really.bigNumber);
        _powerAmounts[power] = amount;
        return amount;
    }

    public bool MarkPowerRemoved(PowerModel power)
    {
        // Keep _addedPowers in attachment order. The removal marker hides the instance from
        // later queries and prevents a second AfterRemoved if a callback still holds it.
        return _removedPowers.Add(power);
    }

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

    public void MarkAfflictionRemoved(AfflictionModel source) => _removedAfflictions.Add(source);

    private IEnumerable<Creature> ExcludeRemoved(IEnumerable<Creature> creatures)
    {
        return creatures.Where(creature => !_removedCreatures.Contains(creature));
    }
}
