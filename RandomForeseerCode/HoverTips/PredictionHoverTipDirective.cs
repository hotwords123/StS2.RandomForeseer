using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Instructions consumed by <see cref="PredictionHoverTipPresentation"/> before vanilla renders the tips.
/// </summary>
internal abstract class PredictionHoverTipDirective : IHoverTip
{
    string IHoverTip.Id => string.Empty;
    bool IHoverTip.IsSmart => false;
    bool IHoverTip.IsDebuff => false;
    bool IHoverTip.IsInstanced => true;
    AbstractModel? IHoverTip.CanonicalModel => null;
}

/// <summary>
/// A provider's alternatives. The current page belongs to the hover, since a provider may reuse this tip.
/// </summary>
internal sealed class PredictionHoverTipPages(IReadOnlyList<IReadOnlyList<IHoverTip>> pages)
    : PredictionHoverTipDirective
{
    public IReadOnlyList<IReadOnlyList<IHoverTip>> Pages { get; } = pages;
}

/// <summary>
/// Removes matching vanilla tips from each page containing this directive.
/// The presentation layer preserves prediction tips and discards the directive before rendering.
/// </summary>
internal sealed class PredictionHoverTipRemoval(Predicate<IHoverTip> matches)
    : PredictionHoverTipDirective
{
    public Predicate<IHoverTip> Matches { get; } = matches;
}
