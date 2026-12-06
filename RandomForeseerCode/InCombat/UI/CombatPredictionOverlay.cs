using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.InCombat.Nodes;
using RandomForeseer.InCombat.Projection;

namespace RandomForeseer.InCombat.UI;

internal static class CombatPredictionOverlay
{
    private const float IndicatorGap = 6f;
    private const float OrbAvoidanceGap = 8f;

    private static readonly Dictionary<Creature, NCombatPredictionDamageIndicator> Indicators = [];

    /// <summary>
    /// Routes the primary and secondary damage projections to each affected creature's indicator.
    /// </summary>
    public static void Show(DamageProjection? primary, DamageProjection? secondary)
    {
        var primarySections = BuildSections(primary);
        var secondarySections = BuildSections(secondary);
        var visibleTargets = primarySections.Keys.Concat(secondarySections.Keys).ToHashSet();
        var staleTargets = Indicators.Keys.Where(target => !visibleTargets.Contains(target)).ToArray();
        foreach (var target in staleTargets)
        {
            Indicators.Remove(target, out var indicator);
            indicator?.QueueFreeSafely();
        }

        foreach (var target in visibleTargets)
        {
            if (!Indicators.TryGetValue(target, out var indicator))
            {
                indicator = CreateIndicator(target);
                if (indicator == null)
                {
                    continue;
                }
            }

            indicator.SetPrediction(
                primarySections.TryGetValue(target, out var primarySection) ? primarySection : null,
                secondarySections.TryGetValue(target, out var secondarySection) ? secondarySection : null);
            indicator.SetHoverTips(EndTurnPredictionCreatureHoverTips.GetHoverTips(target));
        }

        RefreshPositions();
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

    public static void Clear()
    {
        foreach (var indicator in Indicators.Values)
        {
            indicator.QueueFreeSafely();
        }
        Indicators.Clear();
    }

    public static void RefreshPositions()
    {
        if (NCombatRoom.Instance is not { } combatRoom)
        {
            Clear();
            return;
        }

        foreach (var (target, indicator) in Indicators.ToList())
        {
            var creatureNode = combatRoom.GetCreatureNode(target);
            if (creatureNode == null)
            {
                indicator.QueueFreeSafely();
                RemoveIndicator(target, indicator);
                continue;
            }

            var indicatorSize = indicator.GetGlobalRect().Size;
            indicator.GlobalPosition = GetIndicatorPosition(creatureNode, indicatorSize);
            indicator.Modulate = creatureNode.Visuals.Modulate with { A = indicator.Modulate.A };
        }
    }

    private static NCombatPredictionDamageIndicator? CreateIndicator(Creature target)
    {
        var parent = NCombatRoom.Instance?.GetCreatureNode(target)?.GetParent();
        if (parent == null)
        {
            return null;
        }

        var indicator = new NCombatPredictionDamageIndicator(target);
        parent.AddChildSafely(indicator);

        Indicators[target] = indicator;
        return indicator;
    }

    private static void RemoveIndicator(Creature target, NCombatPredictionDamageIndicator indicator)
    {
        if (Indicators.TryGetValue(target, out var existing) && ReferenceEquals(existing, indicator))
        {
            Indicators.Remove(target);
        }
    }

    private static Vector2 GetIndicatorPosition(NCreature creatureNode, Vector2 indicatorSize)
    {
        var intentRect = creatureNode.IntentContainer.GetGlobalRect();
        var anchorTop = creatureNode.Entity.IsPlayer
            ? creatureNode.Hitbox.GetGlobalRect().Position.Y
            : intentRect.Position.Y;
        var position = new Vector2(
            intentRect.GetCenter().X - indicatorSize.X / 2f,
            anchorTop - indicatorSize.Y - IndicatorGap);

        if (creatureNode.OrbManager is { } orbManager)
        {
            var candidateRect = new Rect2(position, indicatorSize);
            var orbNodes = orbManager.GetNode<Control>("%Orbs").GetChildren().OfType<NOrb>();

            foreach (var orb in orbNodes)
            {
                var orbRect = orb.GetNode<Control>("%SelectionReticle").GetGlobalRect().Grow(OrbAvoidanceGap);
                if (candidateRect.Intersects(orbRect))
                {
                    position.Y = Math.Min(position.Y, orbRect.Position.Y - indicatorSize.Y);
                }
            }
        }

        return position;
    }
}
