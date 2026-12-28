using System.Diagnostics;
using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Data;
using RandomForeseer.HoverTips;
using RandomForeseer.Runtime.Run;
using Outcome = RandomForeseer.OutOfCombat.Runtime.RuntimeNeowsBonesPrediction.Outcome;
using Result = RandomForeseer.OutOfCombat.Runtime.RuntimeNeowsBonesPrediction.Result;

namespace RandomForeseer.OutOfCombat.Runtime;

/// <summary>Compare visible effects by pickup, preserving the original history order on each page.</summary>
internal sealed class NeowsBonesProjector(ModSettings settings)
{
    private sealed class OrderTips
    {
        public List<IHoverTip> First { get; } = [];
        public List<IHoverTip> Second { get; } = [];
        public List<IHoverTip> Remaining { get; } = [];

        public IEnumerable<IHoverTip> All => First.Concat(Second).Concat(Remaining);
    }

    public List<IHoverTip> Project(Result result) => result switch
    {
        Result.OffersOnly offers => new RunPredictionProjector(settings, offers.Bones).Project(offers.History),
        Result.BothOrders orders => ProjectOrders(orders.Forward, orders.Reverse),
        _ => throw new UnreachableException()
    };

    /// <summary>Show the order selected by the hover, without repeating the offers already on screen.</summary>
    public List<IHoverTip> Project(Outcome outcome)
    {
        var effects = ProjectEffects(outcome);
        return effects is { Second.Count: 0, Remaining.Count: 0 }
            ? effects.First
            : [OrderTip(outcome), .. effects.All];
    }

    private List<IHoverTip> ProjectOrders(Outcome forward, Outcome reverse)
    {
        // Keep both offers in their original positions when switching pickup order.
        List<IHoverTip> tips = [];
        var forwardTips = ProjectEffects(forward, tips);
        var reverseTips = ProjectEffects(reverse);

        if (forwardTips.First.SequenceEqual(reverseTips.Second, TipComparer) &&
            forwardTips.Second.SequenceEqual(reverseTips.First, TipComparer) &&
            forwardTips.Remaining.SequenceEqual(reverseTips.Remaining, TipComparer))
        {
            tips.AddRange(forwardTips.All);
        }
        else
        {
            tips.Add(PredictionHoverTipFactory.Pages(
                [OrderTip(forward, 1), .. forwardTips.All],
                [OrderTip(reverse, 2), .. reverseTips.All]));
        }

        return tips;
    }

    private OrderTips ProjectEffects(Outcome outcome, List<IHoverTip>? offers = null)
    {
        var projector = new RunPredictionProjector(settings);
        var effects = new OrderTips();
        foreach (var entry in outcome.History.GetFairModeHistory(settings.FairModeEnabled))
        {
            // The top-level claims are already shown by the offers or the open reward page.
            // Offers inside a pickup (e.g. Small Capsule) belong to that pickup instead.
            if (entry.Trace == null)
            {
                if (entry.Event is RelicRewardOffered && offers != null)
                {
                    projector.ProjectEntry(entry, offers);
                }

                continue;
            }

            // A later Silken Tress reward has the same source as its pickup but a separate action.
            var root = entry.Trace.Ancestors().Last();
            var pickup = root.Invocation.Method?.Name == nameof(RelicModel.AfterObtained) ? root.Source : null;
            var destination = pickup switch
            {
                _ when pickup == outcome.First => effects.First,
                _ when pickup == outcome.Second => effects.Second,
                _ => effects.Remaining
            };
            projector.ProjectEntry(entry, destination);
        }

        return effects;
    }

    private static IHoverTip OrderTip(Outcome outcome, int? page = null)
    {
        return PredictionHoverTipFactory.Text("neows_bones_order", description =>
        {
            description.Add("FirstIcon", IconPrefix(outcome.First));
            description.Add("FirstRelic", outcome.First.Title);
            description.Add("SecondIcon", IconPrefix(outcome.Second));
            description.Add("SecondRelic", outcome.Second.Title);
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
