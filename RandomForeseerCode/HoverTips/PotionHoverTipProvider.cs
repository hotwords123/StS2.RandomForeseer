using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;

namespace RandomForeseer.HoverTips;

internal static class PotionHoverTipProvider
{
    public static IReadOnlyList<IHoverTip> GetHoverTips(Control owner)
    {
        var holder = owner as NPotionHolder ?? GetPotionHolderFromPopup(owner);

        return holder is { Potion.Model: { IsMutable: true } potion } &&
               potion is { Owner.RunState: RunState }
            ? PotionPrediction.GetHoverTips(potion)
            : [];
    }

    internal static NPotionHolder? GetPotionHolderFromPopup(Control owner) =>
        owner.GetAncestorOfType<NPotionPopup>() is { } popup &&
        ReferenceEquals(owner, popup._hoverTipBounds)
            ? popup._holder
            : null;
}
