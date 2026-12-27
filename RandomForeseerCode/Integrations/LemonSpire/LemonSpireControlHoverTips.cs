using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.InCombat;
using RandomForeseer.OutOfCombat;

namespace RandomForeseer.Integrations.LemonSpire;

internal interface ILemonSpirePredictionContext
{
    IReadOnlyList<IHoverTip> GetHoverTips();

    bool ShouldRefresh(Player player) => false;

    void RefreshHoverTips(Control owner)
    {
    }
}

internal sealed class LemonSpireHandCardContext(CardModel card) : ILemonSpirePredictionContext
{
    public IReadOnlyList<IHoverTip> GetHoverTips() => CombatCardPrediction.GetHoverTips(card);
}

internal sealed class LemonSpireAncientRelicContext(Player player, RelicModel relic) : ILemonSpirePredictionContext
{
    public IReadOnlyList<IHoverTip> GetHoverTips() => IsStale(player)
        ? []
        : RelicPickupPrediction.GetHoverTips(player, relic);

    public bool ShouldRefresh(Player changed) => ReferenceEquals(changed, player) && IsStale(player);

    public void RefreshHoverTips(Control owner)
    {
        if (owner is not NRelicBasicHolder holder)
        {
            return;
        }

        NHoverTipSet.CreateAndShow(owner, relic.HoverTips)?.SetAlignmentForRelic(holder.Relic);
    }

    private static bool IsStale(Player player)
    {
        try
        {
            var eventModel = RunManager.Instance.EventSynchronizer.GetEventForPlayer(player);
            return eventModel is not AncientEventModel { IsFinished: false } ancient ||
                   ancient.CurrentOptions.Any(option => option is { Relic: not null, WasChosen: true });
        }
        catch
        {
            return false;
        }
    }
}

internal sealed class LemonSpireShopRelicContext(MerchantRelicEntry entry, RelicModel relic) : ILemonSpirePredictionContext
{
    public IReadOnlyList<IHoverTip> GetHoverTips() => entry.Model == relic
        ? MerchantEntryPrediction.GetHoverTips(entry, includeRestock: false)
        : [];
}

internal sealed class LemonSpireShopPotionContext(MerchantPotionEntry entry, PotionModel potion) : ILemonSpirePredictionContext
{
    public IReadOnlyList<IHoverTip> GetHoverTips() => entry.Model == potion
        ? MerchantEntryPrediction.GetHoverTips(entry, includeRestock: false)
        : [];
}

internal sealed class LemonSpireBlitzMerchantContext(BlitzMerchantEntry entry) : ILemonSpirePredictionContext
{
    public BlitzMerchantEntry Entry { get; } = entry;

    public IReadOnlyList<IHoverTip> GetHoverTips() => BlitzMerchantPrediction.GetHoverTips(Entry);

    public bool ShouldRefresh(Player player) => ReferenceEquals(player, Entry.Player);

    public void RefreshHoverTips(Control owner)
    {
        if (!Entry.IsStocked)
        {
            return;
        }

        var alignment = owner.GetIndex() % 3 == 2 ? HoverTipAlignment.Left : HoverTipAlignment.Right;
        NHoverTipSet.CreateAndShow(owner, Entry.HoverTips, alignment)?.SetFollowOwner();
    }
}

internal static class LemonSpireControlHoverTips
{
    private static readonly ConditionalWeakTable<Control, ILemonSpirePredictionContext> Contexts = [];

    public static void Initialize()
    {
        BlitzMerchantPurchasePredictionState.Changed += RefreshActiveHoverTips<LemonSpireBlitzMerchantContext>;
    }

    public static void Register(Control control, ILemonSpirePredictionContext context) =>
        Contexts.AddOrUpdate(control, context);

    public static IReadOnlyList<IHoverTip> GetHoverTips(Control control) =>
        Contexts.TryGetValue(control, out var context)
            ? context.GetHoverTips()
            : [];

    public static BlitzMerchantEntry? GetBlitzEntry(Control control) =>
        Contexts.TryGetValue(control, out var context) && context is LemonSpireBlitzMerchantContext blitz
            ? blitz.Entry
            : null;


    public static void RefreshActiveHoverTips<TContext>(Player player)
        where TContext : ILemonSpirePredictionContext
    {
        foreach (var (control, context) in Contexts)
        {
            try
            {
                if (context is not TContext || !context.ShouldRefresh(player) ||
                    !GodotObject.IsInstanceValid(control) || !NHoverTipSet._activeHoverTips.ContainsKey(control))
                {
                    continue;
                }

                // Rebuilding through the registry applies the current prediction gates.
                NHoverTipSet.Remove(control);
                if (control.IsVisibleInTree() && !control.IsQueuedForDeletion())
                {
                    context.RefreshHoverTips(control);
                }
            }
            catch (Exception ex)
            {
                // UI refresh failures must not interrupt the underlying choice or purchase.
                Entry.Logger.Warn($"Could not refresh lemonSpire hover tips for {typeof(TContext).Name}: {ex}");
            }
        }
    }
}
