using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.ObjectGraph.Policies;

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
        fieldRules: [new("runtime.owned_field", IsOwnedField, GraphFieldAction.CopyOwned)],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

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
