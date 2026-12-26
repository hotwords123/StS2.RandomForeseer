using Godot;

namespace RandomForeseer.HoverTips;

/// <summary>
/// Natural bounds and bottom-aligned offsets of a row-major arrangement.
/// Each entry represents one card or one intact stack, in display order.
/// </summary>
internal sealed record CardLayout(Vector2 Size, int Rows, Vector2[] Positions)
{
    private const float Padding = 4f;
    internal const float MinScale = 0.55f;

    /// <summary>Enumerates row capacities from a single column to a single row.</summary>
    internal static IEnumerable<CardLayout> GetCandidates(Vector2[] sizes)
    {
        // With mixed stack heights, 4 + 1 can be shorter than 3 + 2 despite both using two rows.
        for (var perRow = 1; perRow <= sizes.Length; perRow++)
        {
            var positions = new Vector2[sizes.Length];
            var rows = 0;
            var width = 0f;
            var height = 0f;
            for (var start = 0; start < sizes.Length; start += perRow)
            {
                rows++;
                var end = Math.Min(start + perRow, sizes.Length);
                var rowHeight = 0f;
                for (var i = start; i < end; i++)
                {
                    rowHeight = Math.Max(rowHeight, sizes[i].Y);
                }

                height += rowHeight + (start > 0 ? Padding : 0f);
                var x = 0f;
                for (var i = start; i < end; i++)
                {
                    positions[i] = new Vector2(x, height - sizes[i].Y);
                    x += sizes[i].X + Padding;
                }

                width = Math.Max(width, x - Padding);
            }

            yield return new CardLayout(new Vector2(width, height), rows, positions);
        }
    }

    internal float ScaleToFit(float width, float height = float.PositiveInfinity) =>
        Math.Min(1f, Math.Min(width / Size.X, height / Size.Y));

    /// <summary>
    /// Vanilla side alignment prefers the fewest readable rows, then the narrowest wrap.
    /// If no wrap fits, preserve readability even at the cost of overflow.
    /// </summary>
    internal static (CardLayout Layout, float Scale) FitWidth(IReadOnlyList<CardLayout> candidates, float width)
    {
        var layout = candidates
            .Where(candidate => candidate.Size.X * MinScale <= width)
            .MinBy(candidate => (candidate.Rows, candidate.Size.X)) ?? candidates[0];
        return (layout, Math.Max(MinScale, layout.ScaleToFit(width)));
    }
}
