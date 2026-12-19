using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Rewards;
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
        fieldRules:
        [
            // Synchronous mirrors never resume live tasks or animations on the copied graph.
            CommonGraphRules.ResetGodotObject,
            CommonGraphRules.ResetGameExecutionContext,
            CommonGraphRules.ResetRuntimeExecutionState,
            new("runtime.reward_services", IsRewardService, GraphFieldAction.Reset),
            new("runtime.act_cache", IsDerivedActCache, GraphFieldAction.Reset),
            new("runtime.owned_field", IsOwnedField, GraphFieldAction.CopyOwned)
        ],
        referenceFallback: GraphReferenceStrategy.Clone,
        valueFallback: GraphValueAction.Fields);

    // Extra rewards can already be reachable through CombatRoom when copying the run.
    // Keep the offer and its options, but leave selection, networking and presentation to the live game.
    private static bool IsRewardService(FieldInfo field)
    {
        if (field.DeclaringType == typeof(CardReward))
        {
            return field.Name is nameof(CardReward._synchronizer) or
                nameof(CardReward._selectorStack) or
                nameof(CardReward._currentlyShownScreen);
        }

        // Reward buttons cache the displayed Godot icon on the potion offer itself.
        if (field.DeclaringType == typeof(PotionReward))
        {
            return field.Name == nameof(PotionReward._icon);
        }

        return field.DeclaringType == typeof(RewardsSet) && field.Name == nameof(RewardsSet._synchronizer);
    }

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
