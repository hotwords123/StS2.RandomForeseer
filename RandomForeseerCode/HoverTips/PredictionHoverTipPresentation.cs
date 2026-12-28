using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using RandomForeseer.Data;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Expands one page group per hover before applying removals, resolving bundles and ordering each page.
/// </summary>
internal sealed class PredictionHoverTipPresentation
{
    private readonly IReadOnlyList<IHoverTip>[] _pages;
    private List<IHoverTip>? _removedVanillaTips;

    public int Index { get; private set; }

    public int Count => _pages.Length;

    public IReadOnlyList<IHoverTip> Current => _pages[Index];

    /// <summary>Vanilla tips removed from the initial page. Shared tips are accounted for once per hover.</summary>
    public IReadOnlyList<IHoverTip> RemovedVanillaTips => _removedVanillaTips as IReadOnlyList<IHoverTip> ?? [];

    public PredictionHoverTipPresentation(List<IHoverTip> tips, ModSettings settings)
    {
        var index = tips.FindIndex(static tip => tip is PredictionHoverTipPages);
        if (index < 0)
        {
            _pages = [PreparePage(tips, settings, firstPage: true)];
            return;
        }

        var group = (PredictionHoverTipPages)tips[index];
        if (tips.RemoveAll(static tip => tip is PredictionHoverTipPages) > 1)
        {
            Entry.Logger.Warn("Only one page group is supported per hover. Ignoring additional groups.");
        }

        _pages = new IReadOnlyList<IHoverTip>[group.Pages.Count];
        for (var i = 0; i < group.Pages.Count; i++)
        {
            List<IHoverTip> page = [.. tips];
            page.InsertRange(index, group.Pages[i]);
            _pages[i] = PreparePage(page, settings, firstPage: i == 0);
        }
    }

    public void MoveNext() => Index = (Index + 1) % Count;

    public void MovePrevious() => Index = (Index + Count - 1) % Count;

    private List<IHoverTip> PreparePage(List<IHoverTip> tips, ModSettings settings, bool firstPage)
    {
        ApplyRemovals(tips, firstPage);
        ResolveBundles(tips);
        return ApplyPredictionOrder(tips, settings);
    }

    private void ApplyRemovals(List<IHoverTip> tips, bool firstPage)
    {
        var removals = tips.OfType<PredictionHoverTipRemoval>().ToArray();
        if (removals.Length == 0)
        {
            return;
        }

        tips.RemoveAll(tip =>
        {
            if (tip is PredictionHoverTipRemoval)
            {
                return true;
            }

            if (tip.IsPredictionHoverTip() || !removals.Any(removal => removal.Matches(tip)))
            {
                return false;
            }

            if (firstPage)
            {
                (_removedVanillaTips ??= []).Add(tip);
            }

            return true;
        });
    }

    /// <summary>
    /// Applies presentation-only bundle decisions to the complete tip set.
    /// </summary>
    /// <remarks>
    /// A single prediction bundle expands unless an individual predicted card is also present.
    /// Vanilla card tips do not affect expansion. Any remaining transform bundles share one explanation.
    /// This method must run before <see cref="NHoverTipSet.Init"/> removes duplicates and creates controls.
    /// </remarks>
    private static void ResolveBundles(List<IHoverTip> tips)
    {
        var bundleTips = tips.OfType<PredictionCardBundleHoverTip>().ToList();

        if (bundleTips is [var bundleTip] && !tips.Any(static tip => tip is PredictionCardHoverTip))
        {
            var index = tips.IndexOf(bundleTip);
            tips.RemoveAt(index);
            tips.InsertRange(index, bundleTip.Cards.Select(card =>
                PredictionHoverTipFactory.Card(card, bundleTip.IsDimmed, bundleTip.Source)));
            bundleTips.Clear();
        }

        var transformBundle = bundleTips.Find(static tip => tip.Kind is PredictionCardBundleKind.Transform);
        if (transformBundle is not null)
        {
            var index = tips.IndexOf(transformBundle);
            tips.Insert(index, PredictionHoverTipFactory.Text("transform_bundle_explanation"));
        }
    }

    /// <summary>
    /// Stably orders prediction text and card tips around other tips according to their independent settings.
    /// </summary>
    private static List<IHoverTip> ApplyPredictionOrder(List<IHoverTip> tips, ModSettings settings)
    {
        return
        [
            .. tips.OrderBy(tip =>
            {
                if (tip.IsPredictionTextHoverTip())
                {
                    return settings.PredictionTextHoverTipOrder == PredictionHoverTipOrder.BeforeVanilla ? 0 : 2;
                }

                if (tip.IsPredictionCardHoverTip())
                {
                    return settings.PredictionCardHoverTipOrder == PredictionHoverTipOrder.BeforeVanilla ? 0 : 2;
                }

                return 1;
            })
        ];
    }
}
