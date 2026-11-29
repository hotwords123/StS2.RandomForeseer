using System.Reflection;
using Godot;
using HarmonyLib;
using STS2RitsuLib.Patching.Models;
using STS2RitsuLib.Utils.HarmonyIl;
using Sharing = RandomForeseer.Integrations.LemonSpire.LemonSpireHoverTipSharing<object, object, object>;

namespace RandomForeseer.Integrations.LemonSpire.Patches;

/// <summary>
/// Routes the final send in lemonSpire's <c>SendPlayerItemToChat</c> through the sharing adapter after the item link is built.
/// </summary>
internal sealed class LemonSpirePanelSharePatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_panel_share";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.PlayerPanelChatHelper is { } target
        ? [new(target, "SendPlayerItemToChat")]
        : [];

    private static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        var sharingType = LemonSpireTypes.GetHoverTipSharingType();
        var sendToChat = AccessTools.Method(LemonSpireTypes.ChatStore, "SendToChat");
        var sendPanelSegments = AccessTools.Method(sharingType, nameof(Sharing.SendPanelSegments));

        var rewriter = HarmonyIlRewriter.From(instructions, original);
        var panelShare = rewriter.ReplaceCall("share panel hover tips", sendToChat, sendPanelSegments);
        return rewriter.InstructionsChecked(panelShare);
    }
}

/// <summary>
/// Routes hovered-item lookup and visible-tooltip fallback in lemonSpire's <c>HandleAltRightClick</c> through the sharing adapter.
/// </summary>
internal sealed class LemonSpireAltRightClickSharePatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_alt_right_click_share";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.ItemInputCapture is { } target
        ? [new(target, "HandleAltRightClick")]
        : [];

    private static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        MethodBase original)
    {
        var sharingType = LemonSpireTypes.GetHoverTipSharingType();
        var findItemSegments = AccessTools.Method(LemonSpireTypes.ItemInputResolver, "FindItemAndHoverTipSegments");
        var extractTipSet = AccessTools.Method(original.DeclaringType, "ExtractSegmentsFromHoverTipSet");
        var resolveHoveredItem = AccessTools.Method(sharingType, nameof(Sharing.ResolveHoveredItem));
        var extractDisplayedTipSet = AccessTools.Method(sharingType, nameof(Sharing.ExtractDisplayedTipSet));

        var rewriter = HarmonyIlRewriter.From(instructions, original);
        var hoveredItemShare = rewriter.ReplaceCall("share hovered item tips", findItemSegments, resolveHoveredItem);
        var tipSetShare = rewriter.ReplaceCall("share displayed tip set", extractTipSet, extractDisplayedTipSet);
        return rewriter.InstructionsChecked([hoveredItemShare, tipSetShare]);
    }
}

/// <summary>
/// Provides the sender with the tooltip owner while a teammate-panel input handler runs.
/// </summary>
internal sealed class LemonSpirePanelShareInputPatch : IPatchMethod
{
    [ThreadStatic] internal static Control? Owner;

    public static string PatchId => "lemon_spire_panel_share_input";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets()
    {
        (Type? Type, string Name)[] handlers =
        [
            (LemonSpireTypes.AncientRelicChoiceProvider, "OnRelicGuiInput"),
            (LemonSpireTypes.HandCardProvider, "OnEntryGuiInput"),
            (LemonSpireTypes.PotionProvider, "OnPotionHolderGuiInput"),
            (LemonSpireTypes.ShopProvider, "OnRelicGuiInput"),
            (LemonSpireTypes.ShopProvider, "OnPotionGuiInput"),
            (LemonSpireTypes.BlitzShopEntryPreview, "_GuiInput")
        ];

        return
        [
            .. handlers
                .Where(static handler => handler.Type is not null)
                .Select(static handler => new ModPatchTarget(handler.Type!, handler.Name))
        ];
    }

    private static void Prefix(object? __instance, object[] __args, out Control? __state)
    {
        __state = Owner;

        // Match lemonSpire's Alt+right-click shortcut for sharing displayed hover tips.
        Owner = __args.OfType<InputEventMouseButton>().FirstOrDefault() is
            { Pressed: true, AltPressed: true, ButtonIndex: MouseButton.Right }
            ? __args.OfType<Control>().FirstOrDefault() ?? __instance as Control
            : null;
    }

    private static void Finalizer(Control? __state)
    {
        // Restore the previous owner even when the handler throws.
        Owner = __state;
    }
}
