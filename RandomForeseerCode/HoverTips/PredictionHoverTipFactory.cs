using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Localization;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Creates individual prediction HoverTips without advancing RNG or changing game model state.
/// </summary>
/// <remarks>
/// Model-based methods accept either canonical or prediction/mutable models as supplied by the caller. The factory
/// does not clone or convert the model; callers must choose the model source appropriate for the prediction semantics.
/// </remarks>
internal static class PredictionHoverTipFactory
{
    /// <summary>
    /// Prefix used to identify prediction-owned text and model HoverTips.
    /// </summary>
    public const string HoverTipIdPrefix = $"{Entry.ModId}:Prediction";

    /// <summary>
    /// Hides matching vanilla tips on the page containing this instruction. Place it outside a page group
    /// to apply it to all pages. Prediction tips are always preserved.
    /// </summary>
    public static IHoverTip RemoveVanilla(Predicate<IHoverTip> matches) => new PredictionHoverTipRemoval(matches);

    /// <summary>
    /// Groups already generated alternatives for one hover. Only the first group is displayed.
    /// Each page contains ordinary tips, including any label or switching hint. Shared tips stay outside the group.
    /// </summary>
    public static IHoverTip Pages(params IReadOnlyList<IHoverTip>[] pages)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pages.Length, 2);
        if (pages.Any(page => page.Any(tip => tip is PredictionHoverTipPages)))
        {
            throw new ArgumentException("Hover tip page groups cannot be nested.", nameof(pages));
        }

        return new PredictionHoverTipPages(pages);
    }

    /// <summary>
    /// Creates a prediction tip for one card.
    /// </summary>
    public static IHoverTip Card(CardModel card, bool isDimmed = false, AbstractModel? source = null)
    {
        return new PredictionCardHoverTip(card) { IsDimmed = isDimmed, Source = source };
    }

    /// <summary>
    /// Creates one logical prediction bundle tip from a non-empty card list, optionally dimmed.
    /// </summary>
    /// <remarks>
    /// <paramref name="cards"/> must be in prediction/semantic order and must contain at least one card. Do not
    /// reverse the list for visual stacking; <paramref name="kind"/> is consumed by the presentation layer.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="cards"/> is empty.</exception>
    public static IHoverTip CardBundle(
        IReadOnlyList<CardModel> cards,
        PredictionCardBundleKind kind = PredictionCardBundleKind.Regular,
        bool isDimmed = false,
        AbstractModel? source = null)
    {
        ArgumentOutOfRangeException.ThrowIfZero(cards.Count);
        return new PredictionCardBundleHoverTip(cards, kind) { IsDimmed = isDimmed, Source = source };
    }

    /// <summary>
    /// Creates a prediction tip from a potion's HoverTip.
    /// </summary>
    /// <remarks>
    /// The returned HoverTip is marked instanced and detached from its canonical model so prediction display cannot
    /// mark the potion as discovered.
    /// </remarks>
    public static IHoverTip Potion(PotionModel potion)
    {
        return FromModelHoverTip(potion.HoverTip, potion.Image);
    }

    /// <summary>
    /// Creates a prediction tip from a relic's HoverTip.
    /// </summary>
    /// <remarks>
    /// The returned HoverTip is marked instanced and detached from its canonical model so prediction display cannot
    /// mark the relic as discovered.
    /// </remarks>
    public static IHoverTip Relic(RelicModel relic)
    {
        return FromModelHoverTip(relic.HoverTip, relic.Icon);
    }

    /// <summary>
    /// Creates a prediction tip from an orb's dumb HoverTip.
    /// </summary>
    /// <remarks>
    /// The returned HoverTip is marked instanced and detached from its canonical model.
    /// </remarks>
    public static IHoverTip Orb(OrbModel orb)
    {
        return FromModelHoverTip(orb.DumbHoverTip);
    }

    /// <summary>
    /// Creates a localized, instanced prediction text tip.
    /// </summary>
    /// <param name="key">Localization key stem with <c>.title</c> and <c>.description</c> entries.</param>
    /// <param name="configureDescription">Optional callback to add formatter variables before display.</param>
    /// <param name="icon">Optional model icon displayed beside the title.</param>
    public static IHoverTip Text(
        string key,
        Action<LocString>? configureDescription = null,
        Texture2D? icon = null)
    {
        var title = ModLocalization.Text($"{key}.title");
        var description = ModLocalization.Text($"{key}.description");
        configureDescription?.Invoke(description);

        var tip = new HoverTip(title, description, icon);
        Id(ref tip) = $"{HoverTipIdPrefix}:{key}";
        IsInstanced(ref tip) = true;
        return tip;
    }

    private static HoverTip FromModelHoverTip(HoverTip tip, Texture2D? icon = null)
    {
        Id(ref tip) = $"{HoverTipIdPrefix}:{tip.Id}";
        IsInstanced(ref tip) = true;
        tip.Icon = icon ?? tip.Icon;
        // Vanilla records tips with canonical models as discovered progress. Only change this local copy.
        tip.CanonicalModel = null;
        return tip;
    }

    // These getter-only properties have no setters. Access their compiler-generated fields on the local struct.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<Id>k__BackingField")]
    private static extern ref string Id(ref HoverTip tip);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "<IsInstanced>k__BackingField")]
    private static extern ref bool IsInstanced(ref HoverTip tip);
}
