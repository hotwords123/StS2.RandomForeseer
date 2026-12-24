using System.Diagnostics;
using Godot;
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
                offers.History.GetVisibleHistory(fairModeEnabled),
                offers.Bones),

            Result.BothOrders orders => ProjectOrders(orders.Forward, orders.Reverse, fairModeEnabled),

            _ => throw new UnreachableException()
        };

    /// <summary>Show the order selected by the hover, without repeating the offers already on screen.</summary>
    public static IReadOnlyList<IHoverTip> Project(Outcome outcome, bool fairModeEnabled)
    {
        var visible = outcome.History.GetVisibleHistory(fairModeEnabled).ToArray();
        var effects = ProjectEffects(outcome, visible);
        return effects is { Second.Count: 0, Remaining.Count: 0 }
            ? effects.First
            : [OrderTip(outcome), .. effects.All];
    }

    private static IReadOnlyList<IHoverTip> ProjectOrders(Outcome forward, Outcome reverse, bool fairModeEnabled)
    {
        // Keep both offers in their original positions when switching pickup order.
        var visible = forward.History.GetVisibleHistory(fairModeEnabled).ToArray();
        var shared = RunPredictionProjector.Project(visible.Take(..forward.First.Range.Start), forward.Bones);
        var forwardTips = ProjectEffects(forward, visible);

        var reverseVisible = reverse.History.GetVisibleHistory(fairModeEnabled).ToArray();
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
                [OrderTip(forward, 1), .. forwardTips.All],
                [OrderTip(reverse, 2), .. reverseTips.All])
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

    private static IHoverTip OrderTip(Outcome outcome, int? page = null)
    {
        return PredictionHoverTipFactory.Text("neows_bones_order", description =>
        {
            description.Add("FirstIcon", IconPrefix(outcome.First.Relic));
            description.Add("FirstRelic", outcome.First.Relic.Title);
            description.Add("SecondIcon", IconPrefix(outcome.Second.Relic));
            description.Add("SecondRelic", outcome.Second.Relic.Title);
            description.Add("PageInput", page.HasValue ? PredictionPageInput.GetHint() : string.Empty);
            description.Add("Page", page.GetValueOrDefault());
        });

        static string IconPrefix(RelicModel relic)
        {
            var path = relic.IconPath;
            return !string.IsNullOrEmpty(path) && ResourceLoader.Exists(path)
                ? $"[img=24x24]{path}[/img] "
                : string.Empty;
        }
    }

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
