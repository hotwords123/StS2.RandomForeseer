using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;

namespace RandomForeseer.HoverTips;

/// <summary>
/// A provider's alternatives. The current page belongs to the hover, since a provider may reuse this tip.
/// </summary>
internal sealed class PredictionHoverTipPages(IReadOnlyList<IReadOnlyList<IHoverTip>> pages) : IHoverTip
{
    public IReadOnlyList<IReadOnlyList<IHoverTip>> Pages { get; } = pages;

    string IHoverTip.Id => string.Empty;
    bool IHoverTip.IsSmart => false;
    bool IHoverTip.IsDebuff => false;
    bool IHoverTip.IsInstanced => true;
    AbstractModel? IHoverTip.CanonicalModel => null;
}
