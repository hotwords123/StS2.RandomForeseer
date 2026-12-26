using System.Reflection;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.ObjectGraph.Policies;
using RandomForeseer.Utils;

namespace RandomForeseer.Runtime;

/// <summary>Shares canonical models and copies mutable instances and their reachable state.</summary>
/// <remarks>
/// Reuses type plans across synchronous captures on the main thread. Check any native method
/// for access to global services before calling it on a copy.
/// </remarks>
internal static class RuntimeGraphPolicy
{
    public static GraphCopyPolicy Instance { get; } = new(
        referenceRules: [CommonGraphRules.Models],
        fieldRules:
        [
            // Synchronous mirrors never resume live tasks or animations on the copied graph.
            CommonGraphRules.ResetGodotObject,
            CommonGraphRules.ResetGameExecutionContext,
            CommonGraphRules.ResetRuntimeExecutionState,
            new("runtime.synchronizer", IsSynchronizer, GraphFieldAction.Reset),
            new("runtime.card_selector_stack", IsCardSelectorStack, GraphFieldAction.Reset),
            new("runtime.hover_tips", IsHoverTipSequence, GraphFieldAction.Reset),
            new("runtime.event_callback", IsEventOptionCallback, GraphFieldAction.Reset),
            new("runtime.act_cache", IsDerivedActCache, GraphFieldAction.Reset),
            new("runtime.owned_field", IsOwnedField, GraphFieldAction.CopyOwned)
        ],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

    // Vanilla synchronizers have no common base type. Capture their gameplay data (e.g. inventory)
    // separately. Mod-defined synchronizers may own gameplay state even when their names match.
    private static bool IsSynchronizer(FieldInfo field)
    {
        var type = field.FieldType;

        return type.IsClass &&
               type.Assembly == typeof(RunManager).Assembly &&
               type.Name.EndsWith("Synchronizer", StringComparison.Ordinal) &&
               (NamespaceUtils.IsWithin(type.Namespace, "MegaCrit.Sts2.Core.GameActions.Multiplayer") ||
                NamespaceUtils.IsWithin(type.Namespace, "MegaCrit.Sts2.Core.Multiplayer"));
    }

    private static bool IsCardSelectorStack(FieldInfo field) =>
        field.FieldType == typeof(CardSelectorStack);

    // Presentation sequences can hold deferred iterators. Build prediction tips from model data,
    // since native getters may try to enumerate a field reset to null.
    private static bool IsHoverTipSequence(FieldInfo field) =>
        field.FieldType == typeof(IEnumerable<IHoverTip>);

    // Live choice callbacks can capture services outside the prediction.
    private static bool IsEventOptionCallback(FieldInfo field) =>
        field.DeclaringType == typeof(EventOption) && typeof(Delegate).IsAssignableFrom(field.FieldType);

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
        if (field.DeclaringType == typeof(CardModel))
        {
            return field.Name is nameof(CardModel._keywords) or
                nameof(CardModel._keywordsAddedFromOutside) or
                nameof(CardModel._keywordsRemovedFromOutside) or
                nameof(CardModel._temporaryStarCosts) or
                nameof(CardModel._energyCost);
        }

        if (field.DeclaringType == typeof(CardEnergyCost))
        {
            return field.Name == nameof(CardEnergyCost._localModifiers);
        }

        // Only the dictionary is owned. Models sharing a DynamicVarSet still share its copy.
        return field.DeclaringType == typeof(DynamicVarSet) &&
               field.Name == nameof(DynamicVarSet._vars);
    }
}
