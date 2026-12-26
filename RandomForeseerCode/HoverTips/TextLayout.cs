using Godot;

namespace RandomForeseer.HoverTips;

/// <summary>Natural bounds of one possible arrangement of the text tips.</summary>
internal readonly record struct TextLayout(Vector2 Size, int Columns)
{
    /// <summary>
    /// A vertical flow can change columns only when a contiguous run of children fits.
    /// Keep the tight height of the tallest column for each distinct arrangement.
    /// </summary>
    internal static IEnumerable<TextLayout> GetCandidates(Vector2[] tips, Vector2 spacing, float maxHeight)
    {
        if (tips.Length == 0)
        {
            yield return default;
            yield break;
        }

        var minimum = tips.Max(tip => tip.Y);
        // Emit tighter columns first so an equally good placement keeps the shorter block.
        var heights = new SortedSet<float> { minimum };
        for (var start = 0; start < tips.Length; start++)
        {
            var height = -spacing.Y;
            for (var end = start; end < tips.Length; end++)
            {
                height += spacing.Y + tips[end].Y;
                if (height > maxHeight)
                {
                    break;
                }

                if (height >= minimum)
                {
                    heights.Add(height);
                }
            }
        }

        var layouts = new HashSet<TextLayout>();
        foreach (var limit in heights)
        {
            var size = Vector2.Zero;
            var column = Vector2.Zero;
            var columns = 1;
            foreach (var tip in tips)
            {
                if (column.Y > 0 && column.Y + spacing.Y + tip.Y > limit)
                {
                    size.X += column.X + spacing.X;
                    column = Vector2.Zero;
                    columns++;
                }

                column.X = Math.Max(column.X, tip.X);
                column.Y += (column.Y > 0 ? spacing.Y : 0) + tip.Y;
                size.Y = Math.Max(size.Y, column.Y);
            }

            size.X += column.X;
            var layout = new TextLayout(size, columns);
            if (layouts.Add(layout))
            {
                yield return layout;
            }
        }
    }
}
