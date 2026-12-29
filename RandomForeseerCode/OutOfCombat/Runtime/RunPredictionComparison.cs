using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.HoverTips;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Compares ordered outcomes across run prediction branches, ignoring card instance identity and tip dimming.</summary>
internal static class RunPredictionComparison
{
    private static readonly IEqualityComparer<IHoverTip> TipComparer =
        EqualityComparer<IHoverTip>.Create(static (left, right) => (left, right) switch
        {
            (PredictionCardHoverTip a, PredictionCardHoverTip b) =>
                a.Source?.Id == b.Source?.Id && AreEqual(a.Card, b.Card),

            (PredictionCardBundleHoverTip a, PredictionCardBundleHoverTip b) =>
                a.Source?.Id == b.Source?.Id && a.Kind == b.Kind && AreEqual(a.Cards, b.Cards),

            (HoverTip a, HoverTip b) => a.Id == b.Id && a.Title == b.Title && a.Description == b.Description,

            // Keep the branches separate when a tip's content cannot be compared.
            _ => false
        });

    public static bool AreEqual(CardModel first, CardModel second) =>
        first.Id == second.Id &&
        first.CurrentUpgradeLevel == second.CurrentUpgradeLevel &&
        first.Enchantment?.Id == second.Enchantment?.Id &&
        first.Enchantment?.Amount == second.Enchantment?.Amount;

    public static bool AreEqual(IReadOnlyList<CardModel> first, IReadOnlyList<CardModel> second) =>
        first.Count == second.Count &&
        first.Zip(second).All(pair => AreEqual(pair.First, pair.Second));

    public static bool AreEqual(IReadOnlyList<IHoverTip> first, IReadOnlyList<IHoverTip> second) =>
        first.SequenceEqual(second, TipComparer);
}
