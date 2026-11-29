using MegaCrit.Sts2.Core.Modding;
using RandomForeseer.Integrations.LemonSpire.Patches;
using STS2RitsuLib;
using STS2RitsuLib.Patching.Core;

namespace RandomForeseer.Integrations.LemonSpire;

internal static class LemonSpireIntegration
{
    public const string ModId = "lemonSpire2";
    public static Mod? Mod { get; private set; }

    public static void Register()
    {
        ModLoadCallbacks.RunWhenLoaded(ModId, mod =>
        {
            Mod = mod;
            LemonSpireTypes.Initialize();
            LemonSpireControlHoverTips.Initialize();
            PatchAll();
        });
    }

    private static void PatchAll()
    {
        var patcher = RitsuLibFramework.CreatePatcher(Entry.ModId, "LemonSpire");
        patcher.RegisterPatch<LemonSpireHandCardPredictionPatch>();
        patcher.RegisterPatch<LemonSpireAncientRelicChoicePredictionPatch>();
        patcher.RegisterPatch<LemonSpireAncientRelicChoiceRefreshPatch>();
        patcher.RegisterPatch<LemonSpireShopRelicPredictionPatch>();
        patcher.RegisterPatch<LemonSpireShopPotionPredictionPatch>();
        patcher.RegisterPatch<LemonSpireBlitzMerchantPredictionPatch>();
        patcher.RegisterPatch<LemonSpireHoverTipSnapshotPatch>();
        patcher.RegisterPatch<LemonSpirePanelShareInputPatch>();
        patcher.RegisterPatch<LemonSpirePanelSharePatch>();
        patcher.RegisterPatch<LemonSpireAltRightClickSharePatch>();
        patcher.PatchAll();
    }
}

internal static class LemonSpireTypes
{
    public static Type? ChatStore { get; private set; }
    // Resharper disable once InconsistentNaming
    public static Type? IMsgSegment { get; private set; }
    public static Type? TooltipSegment { get; private set; }
    public static Type? AncientRelicChoiceProvider { get; private set; }
    public static Type? BlitzShopEntryPreview { get; private set; }
    public static Type? HandCardProvider { get; private set; }
    public static Type? PlayerPanelChatHelper { get; private set; }
    public static Type? PotionProvider { get; private set; }
    public static Type? ShopProvider { get; private set; }
    public static Type? ItemInputCapture { get; private set; }
    public static Type? ItemInputResolver { get; private set; }
    public static Type? CardTooltip { get; private set; }

    public static void Initialize()
    {
        ChatStore = FindType("Chat.ChatStore");
        IMsgSegment = FindType("Chat.Message.IMsgSegment");
        TooltipSegment = FindType("Chat.Message.TooltipSegment");
        AncientRelicChoiceProvider = FindType("PlayerStateEx.PanelProvider.AncientRelicChoiceProvider");
        BlitzShopEntryPreview = FindType("PlayerStateEx.PanelProvider.BlitzShopEntryPreview");
        HandCardProvider = FindType("PlayerStateEx.PanelProvider.HandCardProvider");
        PlayerPanelChatHelper = FindType("PlayerStateEx.PanelProvider.PlayerPanelChatHelper");
        PotionProvider = FindType("PlayerStateEx.PanelProvider.PotionProvider");
        ShopProvider = FindType("PlayerStateEx.PanelProvider.ShopProvider");
        ItemInputCapture = FindType("SendGameItem.ItemInputCapture");
        ItemInputResolver = FindType("SendGameItem.ItemInputResolver");
        CardTooltip = FindType("Tooltips.CardTooltip");
    }

    public static Type GetHoverTipSharingType() =>
        typeof(LemonSpireHoverTipSharing<,,>).MakeGenericType(
            IMsgSegment ?? throw new InvalidOperationException("Type not found: IMsgSegment"),
            TooltipSegment ?? throw new InvalidOperationException("Type not found: TooltipSegment"),
            CardTooltip ?? throw new InvalidOperationException("Type not found: CardTooltip"));

    private static Type? FindType(string name)
    {
        var fullName = $"lemonSpire2.{name}";
        return LemonSpireIntegration.Mod?.assemblies
            .Select(assembly => assembly.GetType(fullName))
            .FirstOrDefault(type => type != null);
    }
}
