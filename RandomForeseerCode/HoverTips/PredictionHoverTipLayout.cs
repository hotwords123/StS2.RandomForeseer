using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Coordinates vanilla alignment and fallback placement, and applies the selected geometry to Godot controls.
/// </summary>
internal static class PredictionHoverTipLayout
{
    private const float SideGap = 10f;
    private const float ViewportMargin = PredictionHoverTipLayoutSolver.ViewportMargin;
    internal const float CardHolderTextGap = 10f;

    private static readonly ConditionalWeakTable<NHoverTipCardContainer, Context> Contexts = [];

    private sealed class Context(HoverTipSource source)
    {
        public HoverTipSource Source { get; } = source;

        public CardLayout[]? CardLayouts { get; set; }

        public Vector2? OriginalTextSize { get; set; }

        public bool OriginalReverseFill { get; set; }

        public FlowContainer.AlignmentMode OriginalAlignment { get; set; }
    }

    /// <summary>
    /// Records the hovered object's bounds and alignment before vanilla positioning runs.
    /// </summary>
    /// <remarks>
    /// <see cref="NHoverTipCardContainer.LayoutResizeAndReposition"/> receives only a side anchor, which is
    /// insufficient for source avoidance. Alignment prefixes must call this only after prediction card
    /// controls have been created. The weak-table entry follows the container lifetime.
    /// </remarks>
    public static void RecordContext(
        NHoverTipSet tipSet,
        Rect2 sourceRect,
        HoverTipAlignment alignment = HoverTipAlignment.None,
        float textGap = 0f)
    {
        var container = tipSet._cardHoverTipContainer;
        var text = tipSet._textHoverTipContainer;
        if (Contexts.TryGetValue(container, out var previous) && previous.OriginalTextSize is { } size)
        {
            // Restore the original column breaks before vanilla aligns the same set again.
            text.ReverseFill = previous.OriginalReverseFill;
            text.Alignment = previous.OriginalAlignment;
            ResizeText(text, size);
        }
        else if (text.GetChildCount() > 1)
        {
            // Init estimates one column. Let vanilla position the actual width if the text already wraps.
            text.Notification((int)Container.NotificationSortChildren);
            text.Size = text.Size.Max(text.GetCombinedMinimumSize());
        }

        Contexts.AddOrUpdate(container, new Context(new HoverTipSource(sourceRect, alignment, textGap)));
    }

    /// <summary>
    /// Sizes prediction cards for vanilla side alignment. Vanilla can still move either container
    /// before <see cref="ApplyFallbackIfNeeded"/> checks the complete set.
    /// </summary>
    public static bool TryLayoutPredictionCardTips(
        NHoverTipCardContainer container,
        Vector2 globalStartLocation,
        HoverTipAlignment alignment)
    {
        var tips = container.GetChildren().OfType<Control>().ToArray();
        if (!tips.Any(PredictionHoverTipMeta.IsPredictionCard) || NGame.Instance is not { } game)
        {
            return false;
        }

        var viewportSize = game.GetViewportRect().Size;
        var candidates = MeasureCards(tips);
        var (layout, scale) = CardLayout.FitWidth(candidates, viewportSize.X - ViewportMargin * 2f);
        ApplyCards(container, tips, layout, scale);

        var position = GetSidePosition(globalStartLocation, alignment, container.Size);
        if (Contexts.TryGetValue(container, out var context))
        {
            // The alignment postfix can reuse this measurement before the next alignment or page change.
            context.CardLayouts = candidates;
            container.GlobalPosition = position;
        }
        else
        {
            container.GlobalPosition = ClampToViewport(position, container.Size, viewportSize);
        }

        return true;
    }

    private static CardLayout[] MeasureCards(Control[] tips)
    {
        var sizes = Array.ConvertAll(tips, tip => tip.Size);
        return CardLayout.GetCandidates(sizes).ToArray();
    }

    private static void ApplyCards(
        NHoverTipCardContainer container,
        Control[] tips,
        CardLayout layout,
        float scale)
    {
        for (var i = 0; i < tips.Length; i++)
        {
            tips[i].Scale = Vector2.One * scale;
            tips[i].Position = layout.Positions[i] * scale;
        }

        container.Size = layout.Size * scale;
    }

    /// <summary>
    /// Follows the owner while keeping the relative positions chosen for the prediction cards and text.
    /// </summary>
    public static bool TryFollowOwner(NHoverTipSet tipSet)
    {
        var owner = tipSet._owner;
        if (!tipSet._followOwner || !GodotObject.IsInstanceValid(owner) ||
            NGame.Instance is not { } game ||
            !Contexts.TryGetValue(tipSet._cardHoverTipContainer, out _))
        {
            return false;
        }

        var cardRect = tipSet._cardHoverTipContainer.GetGlobalRect();
        var textContainer = tipSet._textHoverTipContainer;
        var bounds = textContainer.GetChildCount() > 0 ? cardRect.Merge(textContainer.GetGlobalRect()) : cardRect;
        var boundsOffset = bounds.Position - tipSet.GlobalPosition;
        var followPosition = owner.GlobalPosition - tipSet._followOffset + tipSet._extraOffset;
        tipSet.GlobalPosition = ClampToViewport(
            followPosition + boundsOffset,
            bounds.Size,
            game.GetViewportRect().Size,
            margin: 0f) - boundsOffset;

        return true;
    }

    /// <summary>
    /// Converts vanilla's side anchor into the prediction container's top-left position, including the extra gap.
    /// </summary>
    private static Vector2 GetSidePosition(
        Vector2 globalStartLocation,
        HoverTipAlignment alignment,
        Vector2 size)
    {
        return alignment switch
        {
            HoverTipAlignment.Left => globalStartLocation + Vector2.Left * (size.X + SideGap),
            _ => globalStartLocation + Vector2.Right * SideGap
        };
    }

    /// <summary>
    /// Clamps both axes to the viewport margin; oversized content is pinned to the leading margin.
    /// </summary>
    private static Vector2 ClampToViewport(
        Vector2 position,
        Vector2 size,
        Vector2 viewportSize,
        float margin = ViewportMargin)
    {
        var first = Vector2.One * margin;
        return position.Clamp(first, (viewportSize - first - size).Max(first));
    }

    /// <summary>
    /// Keeps vanilla alignment when both containers are visible and clear of each other and the owner.
    /// </summary>
    public static void ApplyFallbackIfNeeded(NHoverTipSet tipSet)
    {
        var cards = tipSet._cardHoverTipContainer;
        if (!Contexts.TryGetValue(cards, out var context) ||
            NGame.Instance is not { } game)
        {
            return;
        }

        var viewport = game.GetViewportRect();
        var text = tipSet._textHoverTipContainer;
        var cardRect = cards.GetGlobalRect();
        var textRect = text.GetGlobalRect();
        var textFits = text.GetChildCount() == 0 ||
            (viewport.Encloses(textRect) && !textRect.Intersects(context.Source.Rect) && !textRect.Intersects(cardRect));
        if (textFits && viewport.Encloses(cardRect) && !cardRect.Intersects(context.Source.Rect))
        {
            return;
        }

        var tips = cards.GetChildren().OfType<Control>().ToArray();
        var solver = new PredictionHoverTipLayoutSolver(
            viewport,
            context.Source,
            context.CardLayouts ?? MeasureCards(tips));

        var sizes = text.GetChildren()
            .OfType<Control>()
            .Where(tip => tip.Visible)
            .Select(tip => tip.GetCombinedMinimumSize().Ceil())
            .ToArray();
        var spacing = new Vector2(text.GetThemeConstant("h_separation"), text.GetThemeConstant("v_separation"));
        var layout = solver.Solve(TextLayout.GetCandidates(sizes, spacing, solver.Bounds.Size.Y));

        if (sizes.Length > 0)
        {
            context.OriginalTextSize = text.Size;
            context.OriginalReverseFill = text.ReverseFill;
            context.OriginalAlignment = text.Alignment;
            ResizeText(text, layout.Text.Size);
            if (!text.Size.IsEqualApprox(layout.Text.Size))
            {
                // The theme or a child's minimum size may have changed during the synchronous flow sort.
                layout = solver.Solve([new TextLayout(text.Size, text.GetLineCount())]);
            }

            text.ReverseFill = layout.ReverseFill;
            // Align short columns against the edge facing the source. Keep vanilla's
            // distribution when the text already overlaps it and gaps may help visibility.
            if (!layout.Text.Intersects(context.Source.Rect))
            {
                text.Alignment = layout.Text.End.Y <= context.Source.Rect.End.Y
                    ? FlowContainer.AlignmentMode.End
                    : FlowContainer.AlignmentMode.Begin;
            }

            text.GlobalPosition = layout.Text.Position;
        }

        ApplyCards(cards, tips, layout.CardLayout, layout.Scale);
        cards.GlobalPosition = layout.Cards.Position;
    }

    private static void ResizeText(VFlowContainer text, Vector2 size)
    {
        // A fractional position can round the height down and force an extra column during sorting.
        text.Position = Vector2.Zero;
        text.Size = size;
        text.Notification((int)Container.NotificationSortChildren);

        // The old minimum width can prevent shrinking until the new height has been sorted.
        text.Size = size.Max(text.GetCombinedMinimumSize());
    }
}
