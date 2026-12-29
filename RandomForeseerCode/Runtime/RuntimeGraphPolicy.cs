using System.Reflection;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Unlocks;
using RandomForeseer.ObjectGraph;
using RandomForeseer.ObjectGraph.Policies;
using RandomForeseer.Utils;

namespace RandomForeseer.Runtime;

/// <summary>Identifies the source run and optional combat shared by all roots of one prediction path.</summary>
/// <remarks>SourceCombat is null for out-of-combat predictions, even while the run still holds a combat room.</remarks>
internal sealed record RuntimeGraphContext(IRunState SourceRun, CombatState? SourceCombat = null)
{
    public bool ShareMap { get; init; }

    public CombatState? RoomCombat { get; } =
        SourceCombat == null && SourceRun.CurrentRoom is CombatRoom room ? room.CombatState : null;

    public PredictionGraphCopier CreateCopier()
    {
        var run = SourceRun as RunState;
        var scope = new PredictionObjectScope(run == null ? 0 : EstimateCapacity(run));
        var copier = new PredictionGraphCopier(scope, RuntimeGraphPolicy.Instance, this);
        if (ShareMap)
        {
            // Forks reuse the map already isolated by the initial capture.
            var map = SourceRun.Map;
            copier.RegisterInitialMapping(map, map);
        }

        if (RoomCombat is { } roomCombat)
        {
            // AfterCombatEnd clears the piles but leaves all combat cards registered.
            // All references to the registry should resolve to the same empty list.
            copier.RegisterInitialMapping(roomCombat._allCards, []);
        }

        if (run != null)
        {
            // Completed floors are read-only during prediction. Keep the current floor isolated
            // because combat, rewards and events can still update its rooms and player records.
            var current = run.CurrentMapPointHistoryEntry;
            foreach (var act in run._mapPointHistory)
            {
                foreach (var floor in act)
                {
                    if (floor != current)
                    {
                        copier.RegisterInitialMapping(floor, floor);
                    }
                }
            }
        }

        return copier;
    }

    // Approximate identity mappings observed in one- to four-player runs. Budget for a
    // typical map without walking its nodes. Larger graphs and later roots can grow the index.
    private int EstimateCapacity(RunState run)
    {
        var capacity = ShareMap || run.Map is NullActMap ? 64 : 180;
        foreach (var act in run._mapPointHistory)
        {
            // Each completed floor needs one mapping. The base estimate covers the current room.
            capacity += act.Count;
        }

        // Unchosen offers can remain registered long after leaving the scene.
        // Count deck cards and their variables instead of the full run registry.
        var perPlayer = RoomCombat == null && SourceCombat == null ? 50 : 70;
        foreach (var player in run._players)
        {
            capacity += perPlayer + 3 * player.Deck.Cards.Count + 2 * player.Relics.Count;
        }

        // Post-combat captures retain player combat state but omit the combat card registry.
        return capacity + 3 * (SourceCombat?._allCards.Count ?? 0);
    }
}

/// <summary>Shares canonical models and copies mutable instances and their reachable state.</summary>
/// <remarks>
/// Use <see cref="RuntimeGraphContext.CreateCopier"/> to include the scene's initial mappings.
/// Type plans are shared across synchronous captures on the main thread.
/// Check native methods for global service access before calling them on a copy.
/// </remarks>
internal static class RuntimeGraphPolicy
{
    public static GraphCopyPolicy Instance { get; } = new(
        referenceRules:
        [
            CommonGraphRules.Models,
            // Mods can identify the live unlock snapshot by reference. Vanilla also reuses
            // temporary star costs when cloning a card, copying only the list that holds them.
            new(
                "runtime.readonly_state",
                type => type == typeof(UnlockState) || type == typeof(TemporaryCardCost),
                GraphReferenceStrategy.Share),
            CommonGraphRules.ExcludeGodotObject,
            CommonGraphRules.ExcludeAnimationState,
            CommonGraphRules.ExcludeExecutionState,
            new("runtime.synchronizer", IsSynchronizer, GraphReferenceStrategy.Exclude),
            new(
                "runtime.card_selector_stack",
                typeof(CardSelectorStack).IsAssignableFrom,
                GraphReferenceStrategy.Exclude),
            new(
                "runtime.combat_state",
                type => typeof(CombatState).IsAssignableFrom(type) || typeof(PlayerCombatState).IsAssignableFrom(type),
                GraphReferenceStrategy.Choose(SelectCombatState)),
            new(
                "runtime.player",
                type => typeof(Player).IsAssignableFrom(type),
                GraphReferenceStrategy.Choose(selection =>
                    SelectRun(selection.GetSource<Player>()._runState, selection))),
            new(
                "runtime.run",
                type => typeof(RunState).IsAssignableFrom(type),
                GraphReferenceStrategy.Choose(selection =>
                    SelectRun(selection.GetSource<IRunState>(), selection)))
        ],
        fieldRules:
        [
            // Refresh reads the original pool. Draws and removals mutate the separate deques.
            new(
                "runtime.original_relics",
                field => field.DeclaringType == typeof(RelicGrabBag) &&
                         field.Name == nameof(RelicGrabBag._originalRelics),
                GraphFieldAction.Keep),
            new("runtime.hover_tips", IsHoverTipSequence, GraphFieldAction.Reset),
            new("runtime.act_cache", IsDerivedActCache, GraphFieldAction.Reset),
            new("runtime.owned_field", IsOwnedField, GraphFieldAction.CopyOwned)
        ],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

    // Run hook subscribers can read CurrentRoom.Encounter while rewards are open. Keep the
    // room and its players connected, but skip previous combats retained by mod caches.
    private static GraphReferenceAction SelectCombatState(GraphReferenceSelection selection) =>
        selection.GetContext<RuntimeGraphContext>() switch
        {
            { SourceCombat: not null } => GraphReferenceAction.Clone,
            { RoomCombat: { } roomCombat }
                when selection.Source == roomCombat ||
                     selection.Source is PlayerCombatState state &&
                     state._player.PlayerCombatState == state &&
                     state._player.Creature.CombatState == roomCombat =>
                GraphReferenceAction.Clone,
            _ => GraphReferenceAction.Exclude
        };

    // Mod caches can retain players from earlier runs with the same NetId. NullRunState does
    // not establish ownership, and the scope may not have reached all current players yet.
    private static GraphReferenceAction SelectRun(IRunState owner, GraphReferenceSelection selection) =>
        owner is RunState && owner != selection.GetContext<RuntimeGraphContext>().SourceRun
            ? GraphReferenceAction.Exclude
            : GraphReferenceAction.Clone;

    // Vanilla synchronizers have no common base type. Capture their gameplay data (e.g. inventory)
    // separately. Mod-defined synchronizers may own gameplay state even when their names match.
    private static bool IsSynchronizer(Type type) =>
        type.IsClass &&
        type.Assembly == typeof(RunManager).Assembly &&
        type.Name.EndsWith("Synchronizer", StringComparison.Ordinal) &&
        (NamespaceUtils.IsWithin(type.Namespace, "MegaCrit.Sts2.Core.GameActions.Multiplayer") ||
         NamespaceUtils.IsWithin(type.Namespace, "MegaCrit.Sts2.Core.Multiplayer"));

    // Presentation sequences can hold deferred iterators. Build prediction tips from model data,
    // since native getters may try to enumerate a field reset to null.
    private static bool IsHoverTipSequence(FieldInfo field) =>
        field.FieldType == typeof(IEnumerable<IHoverTip>);

    // Room generation caches disposable LINQ iterators behind IEnumerable fields. The getters
    // rebuild them from AllEncounters without changing generated rooms or visit counters.
    private static bool IsDerivedActCache(FieldInfo field) =>
        field.DeclaringType == typeof(ActModel) &&
        field.Name is nameof(ActModel._allEncounters) or
            nameof(ActModel._allWeakEncounters) or
            nameof(ActModel._allRegularEncounters) or
            nameof(ActModel._allEliteEncounters) or
            nameof(ActModel._allBossEncounters) or
            nameof(ActModel._allMonsters);

    // Owned fields skip identity registration. Use ordinary copying if another path needs the same object.
    // References inside the field still follow the policy, so CardEnergyCost points back to the copied card.
    private static bool IsOwnedField(FieldInfo field)
    {
        // Each point creates its own containers. The connected points and quest models
        // still need their mappings to preserve cycles and references from other roots.
        if (field.DeclaringType == typeof(MapPoint))
        {
            return field.Name is nameof(MapPoint._quests) or
                nameof(MapPoint.parents) or
                $"<{nameof(MapPoint.Children)}>k__BackingField";
        }

        // Cards and relics clone their variable sets in DeepCloneFields. Other models
        // (e.g. potions) can share a set after a shallow clone.
        if (field.DeclaringType == typeof(CardModel))
        {
            return field.Name is nameof(CardModel._dynamicVars) or
                nameof(CardModel._keywords) or
                nameof(CardModel._keywordsAddedFromOutside) or
                nameof(CardModel._keywordsRemovedFromOutside) or
                nameof(CardModel._temporaryStarCosts) or
                nameof(CardModel._energyCost);
        }

        if (field.DeclaringType == typeof(RelicModel))
        {
            return field.Name == nameof(RelicModel._dynamicVars);
        }

        if (field.DeclaringType == typeof(CardEnergyCost))
        {
            return field.Name == nameof(CardEnergyCost._localModifiers);
        }

        // Individual variables can also be referenced outside the set.
        return field.DeclaringType == typeof(DynamicVarSet) &&
               field.Name == nameof(DynamicVarSet._vars);
    }
}
