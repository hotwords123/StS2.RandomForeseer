using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;
using MegaCrit.Sts2.Core.Nodes.Screens.TreasureRoomRelic;
using RandomForeseer.Common.HoverTips;
using RandomForeseer.Integrations.LemonSpire.Patches;
using STS2RitsuLib.Patching;

namespace RandomForeseer.Integrations.LemonSpire;

/// <summary>
/// Adds Random Foreseer predictions to lemonSpire's item and hover tip shares.
/// </summary>
/// <typeparam name="TMsgSegment">lemonSpire's <c>IMsgSegment</c>.</typeparam>
/// <typeparam name="TTooltipSegment">lemonSpire's <c>TooltipSegment</c>.</typeparam>
/// <typeparam name="TCardTooltip">lemonSpire's <c>CardTooltip</c>.</typeparam>
/// <remarks>
/// The sharing patch binds these types from the loaded lemonSpire assembly so the replacement calls
/// and card conversion delegates use exact signatures without a compile-time reference.
/// </remarks>
internal static class LemonSpireHoverTipSharing<TMsgSegment, TTooltipSegment, TCardTooltip>
    where TTooltipSegment : TMsgSegment
{
    private static readonly Lazy<Action<TMsgSegment[]>> SendToChat =
        new(static () => PrivateAccess.DeclaredMethodDelegate<Action<TMsgSegment[]>>(
            LemonSpireTypes.ChatStore!,
            "SendToChat"));

    private static readonly Lazy<Func<Node, IReadOnlyList<TMsgSegment>>> FindItemAndHoverTipSegments =
        new(static () => PrivateAccess.DeclaredMethodDelegate<Func<Node, IReadOnlyList<TMsgSegment>>>(
            LemonSpireTypes.ItemInputResolver!,
            "FindItemAndHoverTipSegments"));

    private static readonly Lazy<Func<NHoverTipSet, IReadOnlyList<TMsgSegment>>> ExtractSegmentsFromHoverTipSet =
        new(static () => PrivateAccess.DeclaredMethodDelegate<Func<NHoverTipSet, IReadOnlyList<TMsgSegment>>>(
            LemonSpireTypes.ItemInputCapture!,
            "ExtractSegmentsFromHoverTipSet"));

    private static readonly Lazy<Func<IHoverTip, bool, List<TTooltipSegment>>> CreateSegmentsFromHoverTip =
        new(static () => PrivateAccess.DeclaredMethodDelegate<Func<IHoverTip, bool, List<TTooltipSegment>>>(
            LemonSpireTypes.ItemInputResolver!,
            "CreateSegmentsFromHoverTip"));

    private static readonly Lazy<Func<CardModel, TCardTooltip>> FromChatReference =
        new(static () => PrivateAccess.DeclaredMethodDelegate<Func<CardModel, TCardTooltip>>(
            LemonSpireTypes.CardTooltip!,
            "FromChatReference"));

    private static readonly Lazy<Func<TCardTooltip, TTooltipSegment>> ToTooltipSegment =
        new(static () => PrivateAccess.MethodDelegate<Func<TCardTooltip, TTooltipSegment>>(
            LemonSpireTypes.CardTooltip!,
            "ToTooltipSegment"));

    /// <summary>
    /// Sends a teammate-panel message with attachments rebuilt from the owner's active tooltip snapshot when available.
    /// </summary>
    public static void SendPanelSegments(TMsgSegment[] segments)
    {
        if (GetDisplayedTipSet(LemonSpirePanelShareInputPatch.Owner) is { } tipSet &&
            LemonSpireHoverTipSnapshotPatch.GetSnapshot(tipSet) is { } tips)
        {
            segments = BuildShare(segments, tipSet, tips);
        }

        SendToChat.Value(segments);
    }

    /// <summary>
    /// Resolves an Alt+right-click share from the hovered node, using the tip set's owner when the cursor is inside the tip itself.
    /// </summary>
    /// <remarks>
    /// Without a snapshot, the handler receives lemonSpire's item result and can try the visible-tooltip fallback.
    /// </remarks>
    public static IReadOnlyList<TMsgSegment> ResolveHoveredItem(Node node)
    {
        var tipSet = FindDisplayedTipSet(node);
        if (tipSet is not null && LemonSpireHoverTipSnapshotPatch.GetSnapshot(tipSet) is { } tips)
        {
            var itemNode = ReferenceEquals(tipSet, node) || tipSet.IsAncestorOf(node) ? tipSet._owner : node;
            var segments = FindItemAndHoverTipSegments.Value(itemNode);
            return BuildShare(segments, tipSet, tips);
        }

        return FindItemAndHoverTipSegments.Value(node);
    }

    /// <summary>
    /// Builds a share for an active tip set during lemonSpire's visible-tooltip fallback.
    /// </summary>
    /// <remarks>Returns an empty result for a replaced or hidden set so lemonSpire can try the next one.</remarks>
    public static IReadOnlyList<TMsgSegment> ExtractDisplayedTipSet(NHoverTipSet tipSet)
    {
        if (tipSet._owner is not { } owner || !ReferenceEquals(GetDisplayedTipSet(owner), tipSet))
        {
            return [];
        }

        return LemonSpireHoverTipSnapshotPatch.GetSnapshot(tipSet) is { } tips
            ? BuildShare(FindItemAndHoverTipSegments.Value(owner), tipSet, tips)
            : ExtractSegmentsFromHoverTipSet.Value(tipSet);
    }

    /// <summary>
    /// Keeps lemonSpire's primary item link and replaces its attachments with snapshot tips.
    /// </summary>
    /// <remarks>A tooltip-only share includes every captured tip.</remarks>
    private static TMsgSegment[] BuildShare(
        IReadOnlyList<TMsgSegment> segments,
        NHoverTipSet tipSet,
        IHoverTip[] tips)
    {
        if (segments.Count == 0)
        {
            return [.. tips.SelectMany(ConvertTip)];
        }

        return [segments[0], .. GetSupplementalTips(tipSet._owner, tips).SelectMany(ConvertTip)];
    }

    /// <summary>
    /// Removes the ordinary item description already represented by the primary link and preserves all prediction tips.
    /// </summary>
    private static IEnumerable<IHoverTip> GetSupplementalTips(Control owner, IHoverTip[] tips)
    {
        var blitzEntry = owner is NMerchantSlot { Entry: BlitzMerchantEntry entry }
            ? entry
            : LemonSpireControlHoverTips.GetBlitzEntry(owner);
        if (blitzEntry is not null)
        {
            var headerId = new HoverTip(blitzEntry.Title, blitzEntry.Description).Id;
            return tips.Where(tip => tip.Id != headerId);
        }

        AbstractModel? item = owner switch
        {
            NRelicBasicHolder holder => holder.Relic.Model,
            NRelicInventoryHolder holder => holder.Relic.Model,
            NTreasureRoomRelicHolder holder => holder.Relic.Model,
            NPotionHolder holder => holder.Potion?.Model,
            NMerchantSlot { Entry: MerchantRelicEntry relic } => relic.Model,
            NMerchantSlot { Entry: MerchantPotionEntry potion } => potion.Model,
            _ => CombatHoverTipProviders.GetPotionHolderFromPopup(owner)?.Potion?.Model
        };

        return item is null
            ? tips
            : tips.Where(tip => tip.IsPredictionHoverTip() || tip.CanonicalModel?.Id != item.Id);
    }

    /// <summary>
    /// Walks up from the hovered node to find the active tip set containing it or registered to one of its controls.
    /// </summary>
    private static NHoverTipSet? FindDisplayedTipSet(Node node)
    {
        for (var current = node; current != null; current = current.GetParent())
        {
            switch (current)
            {
                case NHoverTipSet { _owner: { } owner } tipSet
                    when ReferenceEquals(GetDisplayedTipSet(owner), tipSet):
                    return tipSet;
                case Control control
                    when (GetDisplayedTipSet(control) ?? GetDisplayedTipSet(GetRelatedTipOwner(control))) is
                    { } activeTipSet:
                    return activeTipSet;
            }
        }

        return null;
    }

    /// <summary>
    /// Resolves the native tooltip owner for potion popups and creature UI that show tips through another control.
    /// </summary>
    private static Control? GetRelatedTipOwner(Control control) => control switch
    {
        NPotionHolder { _popup: { } popup } when GodotObject.IsInstanceValid(popup) => popup._hoverTipBounds,
        NCreature creature => creature.Hitbox,
        _ => null
    };

    /// <summary>
    /// Returns the owner's currently registered, visible tip set and skips sets queued for deletion.
    /// </summary>
    private static NHoverTipSet? GetDisplayedTipSet(Control? owner) =>
        owner is not null && NHoverTipSet._activeHoverTips.TryGetValue(owner, out var tipSet) &&
        tipSet.IsVisibleInTree() && !tipSet.IsQueuedForDeletion()
            ? tipSet
            : null;

    /// <summary>
    /// Converts one displayed tip to chat segments, preserving bundle order and formatted text.
    /// </summary>
    /// <remarks>Skips a failed conversion so the rest of the share can still be sent.</remarks>
    private static IEnumerable<TTooltipSegment> ConvertTip(IHoverTip tip)
    {
        try
        {
            // Prediction cards can be detached from the real player's piles.
            return tip switch
            {
                PredictionCardBundleHoverTip bundle => [.. bundle.Cards.Select(ConvertCard)],
                PredictionCardHoverTip card => [ConvertCard(card.Card)],
                _ => CreateSegmentsFromHoverTip.Value(tip, true)
            };
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Could not share hover tip '{tip.Id}' with lemonSpire: {ex}");
            return [];
        }
    }

    /// <summary>Builds a chat link from a card snapshot, including predictions detached from live piles.</summary>
    private static TTooltipSegment ConvertCard(CardModel card) => ToTooltipSegment.Value(FromChatReference.Value(card));
}
