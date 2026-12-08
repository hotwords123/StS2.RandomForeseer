using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.InCombat.Nodes;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.UI;

internal static class CombatPredictionOverlay
{
    private static readonly Dictionary<Creature, NCombatPredictionDamageIndicator> Indicators = [];

    /// <summary>
    /// Routes the primary and secondary damage projections to each affected creature's indicator.
    /// </summary>
    public static void Show(DamageProjection? primary, DamageProjection? secondary)
    {
        if (NCombatRoom.Instance is not { } combatRoom)
        {
            Clear();
            return;
        }

        var primarySections = BuildSections(primary);
        var secondarySections = BuildSections(secondary);
        var visibleTargets = primarySections.Keys.Concat(secondarySections.Keys).ToHashSet();
        var staleTargets = Indicators.Keys.Where(target => !visibleTargets.Contains(target)).ToArray();
        foreach (var target in staleTargets)
        {
            Remove(target);
        }

        foreach (var target in visibleTargets)
        {
            var indicator = GetOrCreateIndicator(combatRoom, target);
            if (indicator == null)
            {
                continue;
            }

            indicator.SetPrediction(
                primarySections.TryGetValue(target, out var primarySection) ? primarySection : null,
                secondarySections.TryGetValue(target, out var secondarySection) ? secondarySection : null);
            indicator.SetHoverTips(EndTurnPredictionCreatureHoverTips.GetHoverTips(target));
        }
    }

    public static void Clear()
    {
        foreach (var indicator in Indicators.Values)
        {
            indicator.QueueFreeSafely();
        }

        Indicators.Clear();
    }

    public static void Remove(Creature target)
    {
        if (Indicators.Remove(target, out var indicator))
        {
            indicator.QueueFreeSafely();
        }
    }

    private static Dictionary<Creature, DamageIndicatorSection> BuildSections(DamageProjection? projection)
    {
        if (projection is not { DamagePrediction.HasDamage: true })
        {
            return [];
        }

        var hasRisk = projection.Risk.HasVisibleRisk;
        return projection.DamagePrediction.Targets
            .Where(static target => target.DamageLines.Count > 0)
            .ToDictionary(
                static target => target.Target,
                target => new DamageIndicatorSection(target, hasRisk));
    }

    private static NCombatPredictionDamageIndicator? GetOrCreateIndicator(NCombatRoom combatRoom, Creature target)
    {
        if (Indicators.TryGetValue(target, out var indicator) && GodotObject.IsInstanceValid(indicator))
        {
            return indicator;
        }

        if (combatRoom.GetCreatureNode(target) is not { } creatureNode ||
            creatureNode.GetParent() is not { } parent)
        {
            return null;
        }

        indicator = new NCombatPredictionDamageIndicator(creatureNode);
        parent.AddChildSafely(indicator);

        Indicators[target] = indicator;
        return indicator;
    }
}
