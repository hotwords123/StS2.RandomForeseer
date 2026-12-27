using Godot;
using MegaCrit.Sts2.Core.HoverTips;

namespace RandomForeseer.HoverTips;

internal readonly record struct HoverTipSource(Rect2 Rect, HoverTipAlignment Alignment, float TextGap);

/// <summary>
/// Compares side-by-side and stacked arrangements in viewport coordinates. Only the hovered
/// object is protected. Text keeps its natural size and card stacks scale as a unit.
/// </summary>
internal sealed class PredictionHoverTipLayoutSolver(
    Rect2 viewport,
    HoverTipSource source,
    IReadOnlyList<CardLayout> cards)
{
    internal const float ViewportMargin = 12f;
    private const float Gap = 12f;
    private const float Epsilon = 0.001f;

    internal readonly record struct Layout(
        Rect2 Text,
        Rect2 Cards,
        CardLayout CardLayout,
        float Scale,
        bool ReverseFill);

    internal Rect2 Bounds { get; } = viewport.Grow(-ViewportMargin);

    private Layout _best;

    private (
        float Overflow,
        float Covered,
        float ScaleCost,
        int Rows,
        float CardGap,
        float TextGap,
        int Below,
        int Columns)? _score;

    internal Layout Solve(IEnumerable<TextLayout> textLayouts)
    {
        _score = null;
        var preferredSide = source.Alignment == HoverTipAlignment.Right ? Vector2.Right : Vector2.Left;
        var sideRoom = Math.Max(source.Rect.Position.X - viewport.Position.X, viewport.End.X - source.Rect.End.X);

        foreach (var text in textLayouts)
        {
            if (text.Columns == 0)
            {
                PlaceCards(text, Vector2.Zero);
                continue;
            }

            // Try to keep the cards centered with text beside the source. When neither
            // side fits, prefer a shared row. Compare both partitions before deciding.
            var (first, second) = text.Size.X + source.TextGap <= sideRoom
                ? (Vector2.Up, preferredSide)
                : (preferredSide, Vector2.Up);
            PlaceCards(text, first);
            PlaceCards(text, -first);
            PlaceCards(text, second);
            PlaceCards(text, -second);
        }

        return _best;
    }

    // Any two disjoint blocks are separated on at least one axis. Reserve a strip for text
    // on that axis, leaving its position on the other axis free until the card size is known.
    private void PlaceCards(TextLayout text, Vector2 textSide)
    {
        var reserve = (text.Size + Vector2.One * Gap) * textSide;
        var first = Bounds.Position - reserve.Min(Vector2.Zero);
        var end = Bounds.End - reserve.Max(Vector2.Zero);
        var center = source.Rect.GetCenter();
        var available = end - first;

        foreach (var card in cards)
        {
            var maxScale = card.ScaleToFit(available.X, available.Y);
            if (maxScale < CardLayout.MinScale)
            {
                // Spill trailing text instead of shrinking the cards below the readable minimum.
                if (textSide.X >= 0 && textSide.Y >= 0)
                {
                    var preview = new Rect2(first, card.Size * CardLayout.MinScale);
                    var trailing = new Rect2(first + (preview.Size + Vector2.One * Gap) * textSide, text.Size);
                    Evaluate(new Layout(trailing, preview, card, CardLayout.MinScale, false), text.Columns);
                }

                continue;
            }

            TryFit(source.Rect.Position.Y - first.Y, card.Size.Y, Vector2.Up);
            TryFit(end.Y - source.Rect.End.Y, card.Size.Y, Vector2.Down);
            TryFit(source.Rect.Position.X - first.X, card.Size.X, Vector2.Left);
            TryFit(end.X - source.Rect.End.X, card.Size.X, Vector2.Right);

            // If all four sides are too small, a corner minimizes the remaining intersection.
            // Compare both sizes so full-size cards win when shrinking buys no visibility.
            TryCorners(maxScale);
            if (CardLayout.MinScale < maxScale)
            {
                TryCorners(CardLayout.MinScale);
            }

            void TryFit(float space, float extent, Vector2 direction)
            {
                // A small gap at the screen edge should not force full-size cards into a corner.
                var scale = extent * maxScale <= space ? maxScale : (space - Gap) / extent;
                if (scale < CardLayout.MinScale)
                {
                    return;
                }

                var size = card.Size * scale;
                var anchor = center - size / 2 + direction * ((source.Rect.Size + size) / 2 + Vector2.One * Gap);
                Consider(anchor.Clamp(first, (end - size).Max(first)), scale);
            }

            void TryCorners(float scale)
            {
                var last = (end - card.Size * scale).Max(first);
                Consider(first, scale);
                Consider(last, scale);
                Consider(new Vector2(first.X, last.Y), scale);
                Consider(new Vector2(last.X, first.Y), scale);
            }

            void Consider(Vector2 position, float scale)
            {
                var preview = new Rect2(position, card.Size * scale);
                if (textSide.X != 0)
                {
                    PlaceRow(text, preview, card, scale, textSide.X < 0);
                }
                else if (textSide.Y != 0)
                {
                    PlaceColumn(text, preview, card, scale, textSide.Y < 0);
                }
                else
                {
                    Evaluate(new Layout(default, preview, card, scale, false), 0);
                }
            }
        }
    }

    private void PlaceRow(TextLayout text, Rect2 preview, CardLayout card, float scale, bool left)
    {
        var size = text.Size;
        var origin = source.Rect.Position;
        var end = source.Rect.End;
        var first = Bounds.Position;
        var last = (Bounds.End - size).Max(first);
        var x = left ? origin.X - source.TextGap - size.X : end.X + source.TextGap;
        var above = preview.End.Y <= origin.Y;
        var below = preview.Position.Y >= end.Y;

        if (x >= viewport.Position.X && x + size.X <= viewport.End.X)
        {
            // Use the available slack to bring side text up to the source. Only slide cards
            // horizontally when they already clear the source vertically.
            if (above || below)
            {
                var cardX = left
                    ? Math.Max(preview.Position.X, x + size.X + Gap)
                    : Math.Min(preview.Position.X, x - Gap - preview.Size.X);
                preview.Position = new Vector2(cardX, preview.Position.Y)
                    .Clamp(first, (Bounds.End - preview.Size).Max(first));
            }

            x = left ? Math.Min(x, preview.Position.X - Gap - size.X) : Math.Max(x, preview.End.X + Gap);
            Place(x, below && end.Y - size.Y >= first.Y ? end.Y - size.Y : origin.Y);
        }
        else if ((above && origin.Y - size.Y >= first.Y) || (below && end.Y <= last.Y))
        {
            // Neither block needs the source's height. Center the complete row on its facing edge.
            var width = size.X + Gap + preview.Size.X;
            var start = Mathf.Clamp(
                source.Rect.GetCenter().X - width / 2,
                first.X,
                Math.Max(first.X, Bounds.End.X - width));
            var edge = above
                ? Math.Max(preview.End.Y, first.Y + size.Y)
                : Math.Min(preview.Position.Y, last.Y);
            preview.Position = new Vector2(left ? start + size.X + Gap : start, above ? edge - preview.Size.Y : edge);
            Place(left ? start : start + preview.Size.X + Gap, above ? edge - size.Y : edge);
        }
        else
        {
            x = left ? first.X : last.X;
            Place(x, origin.Y - Gap - size.Y);
            Place(x, end.Y + Gap);
        }

        void Place(float px, float py)
        {
            var rect = new Rect2(px, Mathf.Clamp(py, first.Y, last.Y), size.X, size.Y);
            Evaluate(new Layout(rect, preview, card, scale, left), text.Columns);
        }
    }

    private void PlaceColumn(TextLayout text, Rect2 preview, CardLayout card, float scale, bool above)
    {
        var size = text.Size;
        var first = Bounds.Position;
        var last = (Bounds.End - size).Max(first);
        var top = above ? first.Y : preview.End.Y + Gap;
        var bottom = Math.Max(top, above ? preview.Position.Y - Gap - size.Y : last.Y);
        var y = above ? source.Rect.End.Y - size.Y : source.Rect.Position.Y;
        var left = source.Rect.Position.X - source.TextGap - size.X;
        var right = source.Rect.End.X + source.TextGap;
        var fitsLeft = left >= viewport.Position.X;
        var fitsRight = right + size.X <= viewport.End.X;

        // Align with the source edge facing the cards. If neither side fits, move past the source.
        if (!fitsLeft && !fitsRight)
        {
            y = above ? source.Rect.Position.Y - Gap - size.Y : source.Rect.End.Y + Gap;
        }

        y = Mathf.Clamp(y, top, bottom);
        var reverse = source.Alignment == HoverTipAlignment.Left;
        float x;
        if (y + size.Y <= source.Rect.Position.Y || y >= source.Rect.End.Y)
        {
            x = Mathf.Clamp(source.Rect.GetCenter().X - size.X / 2, first.X, last.X);
        }
        else if (fitsLeft || fitsRight)
        {
            reverse = fitsLeft && (!fitsRight || reverse);
            x = reverse ? left : right;
        }
        else
        {
            reverse = source.Rect.GetCenter().X >= Bounds.GetCenter().X;
            x = reverse ? first.X : last.X;
        }

        Evaluate(new Layout(new Rect2(x, y, size.X, size.Y), preview, card, scale, reverse), text.Columns);
    }

    private void Evaluate(Layout layout, int columns)
    {
        var (text, card, cardLayout, scale, _) = layout;
        var covered = source.Rect.Intersection(text).Area + source.Rect.Intersection(card).Area;

        // After visibility and card readability, keep the cards, then the text, close to the source.
        // Prefer an extra text column over moving an attached row from above to below.
        var score = (
            Overflow(text) + Overflow(card),
            covered,
            -scale,
            cardLayout.Rows,
            Separation(card),
            Separation(text),
            card.End.Y <= source.Rect.Position.Y ? 0 : 1,
            columns);
        if (_score == null || score.CompareTo(_score.Value) < 0)
        {
            _score = score;
            _best = layout;
        }
    }

    // A block is attached while its nearest edge is within the normal tip gap.
    private float Separation(Rect2 rect)
    {
        if (!rect.HasArea())
        {
            return 0;
        }

        var distance = (rect.Position - source.Rect.End).Max(source.Rect.Position - rect.End);
        return Math.Max(0, Math.Max(distance.X, distance.Y) - Gap - Epsilon);
    }

    private float Overflow(Rect2 rect)
    {
        // Overflow candidates extend only to the right or down. Ignore subpixel rounding.
        var excess = rect.End - viewport.End;
        return Math.Max(0, Math.Max(excess.X, excess.Y) - Epsilon);
    }
}
