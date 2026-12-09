using Godot;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Combat;
using RandomForeseer.Common;
using RandomForeseer.HoverTips;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.Localization;

namespace RandomForeseer.InCombat.UI;

internal static class EndTurnPredictionCreatureHoverTips
{
    private const string BlockStatusNone = "none";
    private const string BlockStatusBlocked = "blocked";
    private const string BlockStatusPartial = "partial";

    private static readonly Dictionary<Creature, IReadOnlyList<IHoverTip>> TipsByTarget = [];

    [ThreadStatic] internal static NCreature? HoverSource;

    public static void Set(DamagePrediction prediction, IPredictionRisk risk)
    {
        TipsByTarget.Clear();

        IHoverTip[] warningTips = [.. risk.ToHoverTips()];

        foreach (var (target, detail) in prediction.ByTarget)
        {
            if (detail.Entries.Count == 0)
            {
                continue;
            }

            var detailTip = PredictionHoverTipFactory.Text("end_turn_damage_details", description =>
            {
                description.Add("Creature", target.Name);
                description.Add("DiesWithoutDamage",
                    detail.WasTargetKilled && detail.Entries.All(static entry => entry.IsKillEffect));
                description.Add("TotalDamage", detail.TotalDamage);
                description.Add("TotalUnblockedDamage", detail.TotalUnblockedDamage);
                description.Add("BlockStatus", GetBlockStatus(detail.TotalDamage, detail.TotalUnblockedDamage));
                description.Add("WasTargetKilled", detail.WasTargetKilled);
                description.Add("Lines", [.. detail.Entries.Select(FormatDamageLine)]);
            });

            TipsByTarget[target] = [detailTip, .. warningTips];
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

    private static string FormatDamageLine(DamagePredictionEntry entry)
    {
        if (entry.IsSkippedByStun)
        {
            var stunnedLoc = ModLocalization.Text("end_turn_damage_details.stunned_attack_line");
            stunnedLoc.Add("Source", entry.Source.GetTitle());
            return stunnedLoc.GetFormattedText();
        }

        var loc = ModLocalization.Text("end_turn_damage_details.line");
        loc.Add("Source", entry.Source.GetTitle());
        loc.Add("IsKillEffect", entry.IsKillEffect);
        loc.Add("Damage", entry.Damage);
        loc.Add("UnblockedDamage", entry.UnblockedDamage);
        loc.Add("BlockStatus", GetBlockStatus(entry.Damage, entry.UnblockedDamage));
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
