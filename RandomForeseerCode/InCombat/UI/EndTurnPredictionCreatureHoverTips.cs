using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Common;
using RandomForeseer.Common.HoverTips;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.Localization;

namespace RandomForeseer.InCombat.UI;

internal static class EndTurnPredictionCreatureHoverTips
{
    private const string BlockStatusNone = "none";
    private const string BlockStatusBlocked = "blocked";
    private const string BlockStatusPartial = "partial";

    private static readonly Dictionary<Creature, IReadOnlyList<IHoverTip>> TipsByTarget = [];

    [ThreadStatic]
    internal static NCreature? HoverSource;

    public static void Set(DamagePrediction prediction, IPredictionRisk risk)
    {
        TipsByTarget.Clear();

        IHoverTip[] warningTips = [.. risk.ToHoverTips()];

        foreach (var target in prediction.Targets)
        {
            if (target.DamageLines.Count == 0)
            {
                continue;
            }

            var detailTip = PredictionHoverTipFactory.Text("end_turn_damage_details", description =>
            {
                description.Add("Creature", target.Target.Name);
                description.Add("TotalDamage", target.TotalDamage);
                description.Add("TotalUnblockedDamage", target.TotalUnblockedDamage);
                description.Add("BlockStatus", GetBlockStatus(target.TotalDamage, target.TotalUnblockedDamage));
                description.Add("WasTargetKilled", target.WasTargetKilled);
                description.Add("Lines", [.. target.DamageLines.Select(FormatDamageLine)]);
            });

            TipsByTarget[target.Target] = [detailTip, .. warningTips];
        }
    }

    public static void Clear()
    {
        TipsByTarget.Clear();
    }

    public static IReadOnlyList<IHoverTip> GetHoverTips(Creature creature)
    {
        return TipsByTarget.TryGetValue(creature, out var tips)
            ? tips
            : [];
    }

    public static IReadOnlyList<IHoverTip> ForCreature(Control owner) =>
        HoverSource is { } source && ReferenceEquals(owner, source.Hitbox)
            ? GetHoverTips(source.Entity)
            : [];

    private static string FormatDamageLine(DamagePredictionLine line)
    {
        var loc = ModLocalization.Text("end_turn_damage_details.line");
        loc.Add("Source", line.Source.GetTitle());
        loc.Add("Damage", line.Damage);
        loc.Add("UnblockedDamage", line.UnblockedDamage);
        loc.Add("BlockStatus", GetBlockStatus(line.Damage, line.UnblockedDamage));
        return loc.GetFormattedText();
    }

    private static string GetBlockStatus(decimal totalDamage, decimal totalUnblockedDamage)
    {
        if (totalDamage == totalUnblockedDamage)
        {
            return BlockStatusNone;
        }

        return totalUnblockedDamage == 0
            ? BlockStatusBlocked
            : BlockStatusPartial;
    }
}
