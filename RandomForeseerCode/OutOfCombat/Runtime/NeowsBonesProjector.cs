using System.Diagnostics;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;
using Outcome = RandomForeseer.OutOfCombat.Runtime.RuntimeNeowsBonesPrediction.Outcome;
using Result = RandomForeseer.OutOfCombat.Runtime.RuntimeNeowsBonesPrediction.Result;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Compare visible effects by pickup, preserving the original history order on each page.</summary>
internal static class NeowsBonesProjector
{
    private sealed record OrderTips(
        IReadOnlyList<IHoverTip> First,
        IReadOnlyList<IHoverTip> Second,
        IReadOnlyList<IHoverTip> Remaining)
    {
        public IEnumerable<IHoverTip> All => First.Concat(Second).Concat(Remaining);
    }

    public static IReadOnlyList<IHoverTip> Project(Result result, bool fairModeEnabled) =>
        result switch
        {
            Result.OffersOnly offers => RunPredictionProjector.Project(
                RunPredictionProjector.GetVisibleHistory(offers.History, fairModeEnabled),
                offers.Bones),

            Result.BothOrders orders => ProjectOrders(orders.Forward, orders.Reverse, fairModeEnabled),

            _ => throw new UnreachableException()
        };

    private static IReadOnlyList<IHoverTip> ProjectOrders(Outcome forward, Outcome reverse, bool fairModeEnabled)
    {
        // Keep both offers in their original positions when switching pickup order.
        var visible = RunPredictionProjector.GetVisibleHistory(forward.History, fairModeEnabled).ToArray();
        var shared = RunPredictionProjector.Project(visible.Take(..forward.First.Range.Start), forward.Bones);
        var forwardTips = ProjectEffects(forward, visible);

        var reverseVisible = RunPredictionProjector.GetVisibleHistory(reverse.History, fairModeEnabled).ToArray();
        var reverseTips = ProjectEffects(reverse, reverseVisible);

        if (forwardTips.First.SequenceEqual(reverseTips.Second, TipComparer) &&
            forwardTips.Second.SequenceEqual(reverseTips.First, TipComparer) &&
            forwardTips.Remaining.SequenceEqual(reverseTips.Remaining, TipComparer))
        {
            return [.. shared, .. forwardTips.All];
        }

        return
        [
            .. shared,
            PredictionHoverTipFactory.Pages(
                [OrderTip(1, forward), .. forwardTips.All],
                [OrderTip(2, reverse), .. reverseTips.All])
        ];
    }

    private static OrderTips ProjectEffects(Outcome outcome, IReadOnlyList<RunPredictionHistoryEntry> visible)
    {
        // The ranges refer to the full history. Take clips to the visible prefix even mid-pickup.
        return new OrderTips(
            RunPredictionProjector.Project(visible.Take(outcome.First.Range), outcome.First.Relic),
            RunPredictionProjector.Project(visible.Take(outcome.Second.Range), outcome.Second.Relic),
            RunPredictionProjector.Project(visible.Take(outcome.Second.Range.End..)));
    }

    private static IHoverTip OrderTip(int page, Outcome outcome) =>
        PredictionHoverTipFactory.Text("neows_bones_order", description =>
        {
            description.Add("Page", page);
            description.Add("FirstRelic", outcome.First.Relic.Title.GetFormattedText());
            description.Add("SecondRelic", outcome.Second.Relic.Title.GetFormattedText());
        });

    private static readonly IEqualityComparer<IHoverTip> TipComparer =
        EqualityComparer<IHoverTip>.Create(static (left, right) => (left, right) switch
        {
            (PredictionCardHoverTip a, PredictionCardHoverTip b) =>
                a.Source?.Id == b.Source?.Id && CardKey(a.Card) == CardKey(b.Card),

            (PredictionCardBundleHoverTip a, PredictionCardBundleHoverTip b) =>
                a.Source?.Id == b.Source?.Id && a.Kind == b.Kind &&
                a.Cards.Select(CardKey).SequenceEqual(b.Cards.Select(CardKey)),

            (HoverTip a, HoverTip b) => a.Id == b.Id && a.Title == b.Title && a.Description == b.Description,

            _ => false
        });

    private static (ModelId Id, int Upgrade, ModelId? Enchantment, int? Amount) CardKey(CardModel card) =>
        (card.Id, card.CurrentUpgradeLevel, card.Enchantment?.Id, card.Enchantment?.Amount);
}
