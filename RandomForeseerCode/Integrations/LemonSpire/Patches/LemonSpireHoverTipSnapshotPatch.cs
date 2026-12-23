using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.HoverTips;
using RandomForeseer.Utils;
using STS2RitsuLib.Patching.Models;

namespace RandomForeseer.Integrations.LemonSpire.Patches;

internal sealed class LemonSpireHoverTipSnapshotPatch : IPatchMethod
{
    // Each page owns both containers, even when empty. Either identifies the full page snapshot.
    // Switching back to a cached page restores its containers without calling Init again.
    private static readonly ConditionalWeakTable<NHoverTipCardContainer, IHoverTip[]> Snapshots = [];

    public static string PatchId => "lemon_spire_hover_tip_snapshot";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() =>
        [new(typeof(NHoverTipSet), nameof(NHoverTipSet.Init))];

    [HarmonyPriority(Priority.Last)]
    private static void Prefix(NHoverTipSet __instance, ref IEnumerable<IHoverTip> hoverTips)
    {
        var tips = hoverTips.Materialize();
        hoverTips = tips;
        if (tips.Any(static tip => tip.IsPredictionHoverTip()))
        {
            Snapshots.AddOrUpdate(__instance._cardHoverTipContainer, [.. IHoverTip.RemoveDupes(tips)]);
        }
        else
        {
            Snapshots.Remove(__instance._cardHoverTipContainer);
        }
    }

    /// <summary>
    /// Gets the complete displayed tip list for a set that includes predictions.
    /// </summary>
    public static IHoverTip[]? GetSnapshot(NHoverTipSet tipSet) =>
        Snapshots.TryGetValue(tipSet._cardHoverTipContainer, out var tips) ? tips : null;
}
