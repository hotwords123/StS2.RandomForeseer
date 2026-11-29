using Godot;

namespace RandomForeseer.Common.HoverTips;

/// <summary>
/// Identifies prediction card nodes during hover tip layout.
/// </summary>
internal static class PredictionHoverTipMeta
{
    private static readonly StringName PredictionCardTipMeta = $"{Entry.ModId}_PredictionCard";

    /// <summary>
    /// Marks a card or bundle root so the container layout patch knows that custom prediction layout is required.
    /// </summary>
    public static void MarkPredictionCard(Node node) => node.SetMeta(PredictionCardTipMeta, Variant.From(true));

    /// <summary>
    /// Returns whether a top-level card-container child participates in prediction layout.
    /// </summary>
    public static bool IsPredictionCard(Node node) => node.HasMeta(PredictionCardTipMeta);
}
