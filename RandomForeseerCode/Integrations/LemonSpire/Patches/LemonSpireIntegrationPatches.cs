using Godot;
using MegaCrit.Sts2.Core.Entities.Merchant;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Potions;
using MegaCrit.Sts2.Core.Nodes.Relics;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using RandomForeseer.Utils;
using STS2RitsuLib.Patching.Models;

namespace RandomForeseer.Integrations.LemonSpire.Patches;

internal sealed class LemonSpireHandCardPredictionPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_hand_card_prediction";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.HandCardProvider is { } target
        ? [new(target, "UpdateContent")]
        : [];

    private static void Postfix(Control content)
    {
        foreach (var entry in content.Descendants().OfType<NDeckHistoryEntry>())
        {
            LemonSpireControlHoverTips.Register(entry, new LemonSpireHandCardContext(entry.Card));
        }
    }
}

internal sealed class LemonSpireAncientRelicChoicePredictionPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_ancient_relic_prediction";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.AncientRelicChoiceProvider is { } target
        ? [new(target, "AddRelicItem")]
        : [];

    private static void Prefix(HBoxContainer row, out HashSet<Control> __state)
    {
        __state = [.. row.Descendants()];
    }

    private static void Postfix(HBoxContainer row, Player player, RelicModel relic, HashSet<Control> __state)
    {
        var holder = row.Descendants().OfType<NRelicBasicHolder>().FirstOrDefault(c => !__state.Contains(c));
        if (holder != null)
        {
            LemonSpireControlHoverTips.Register(holder, new LemonSpireAncientRelicContext(player, relic));
        }
    }
}

internal sealed class LemonSpireAncientRelicChoiceRefreshPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_ancient_relic_choice_refresh";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.AncientRelicChoiceProvider is not null
        ? [new(typeof(EventSynchronizer), nameof(EventSynchronizer.ChooseOptionForEvent))]
        : [];

    private static void Postfix(Player player)
    {
        LemonSpireControlHoverTips.RefreshActiveHoverTips<LemonSpireAncientRelicContext>(player);
    }
}

internal sealed class LemonSpireShopRelicPredictionPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_shop_relic_prediction";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.ShopProvider is { } target
        ? [new(target, "AddRelicItem")]
        : [];

    private static void Prefix(HBoxContainer row, out HashSet<Control> __state)
    {
        __state = [.. row.Descendants()];
    }

    private static void Postfix(HBoxContainer row, MerchantRelicEntry entry, HashSet<Control> __state)
    {
        var holder = row.Descendants().OfType<NRelicBasicHolder>().FirstOrDefault(c => !__state.Contains(c));
        if (holder?._model is { } relic)
        {
            LemonSpireControlHoverTips.Register(holder, new LemonSpireShopRelicContext(entry, relic));
        }
    }
}

internal sealed class LemonSpireShopPotionPredictionPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_shop_potion_prediction";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.ShopProvider is { } target
        ? [new(target, "AddPotionItem")]
        : [];

    private static void Prefix(HBoxContainer row, out HashSet<Control> __state)
    {
        __state = [.. row.Descendants()];
    }

    private static void Postfix(HBoxContainer row, MerchantPotionEntry entry, HashSet<Control> __state)
    {
        var holder = row.Descendants().OfType<NPotionHolder>().FirstOrDefault(c => !__state.Contains(c));
        if (holder?.Potion?.Model is { } potion)
        {
            LemonSpireControlHoverTips.Register(holder, new LemonSpireShopPotionContext(entry, potion));
        }
    }
}

internal sealed class LemonSpireBlitzMerchantPredictionPatch : IPatchMethod
{
    public static string PatchId => "lemon_spire_blitz_merchant_prediction";

    public static bool IsCritical => false;

    public static ModPatchTarget[] GetTargets() => LemonSpireTypes.BlitzShopEntryPreview is { } target
        ? [new(target, "Create")]
        : [];

    private static void Postfix(Control __result, BlitzMerchantEntry entry)
    {
        LemonSpireControlHoverTips.Register(__result, new LemonSpireBlitzMerchantContext(entry));
    }
}
