using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.InCombat.ObjectGraph;

/// <summary>Shares canonical/mutable model dispatch and ordinary managed field copying over the common rules.</summary>
/// <remarks>
/// Reuses type plans across synchronous, single-threaded captures. Capture alone does not authorize
/// running original gameplay methods.
/// </remarks>
internal static class CombatGraphPolicy
{
    public static GraphCopyPolicy Instance { get; } = new(
        referenceRules: [CommonGraphRules.Models],
        fieldRules: [new("combat.owned_field", IsOwnedField, GraphFieldAction.CopyOwned)],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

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

        return field.DeclaringType == typeof(DynamicVarSet) &&
               field.Name == nameof(DynamicVarSet._vars);
    }
}
