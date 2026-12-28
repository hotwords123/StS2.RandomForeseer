using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors the merchant card generation phases of <see cref="Hook"/>.</summary>
internal static class MerchantHookMirrors
{
    private delegate void ResultHook(
        AbstractModel listener,
        RunContext context,
        Player player,
        List<CardCreationResult> cards);

    private static readonly MethodMirrorRegistry<ResultHook> Results = MirrorRegistry.Define<ResultHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.ModifyMerchantCardCreationResults))!,
        static (_, _, _, _) => { });

    static MerchantHookMirrors()
    {
        // These overrides clone the offered card on the copied player's run.
        RegisterResult<FrozenEgg>();
        RegisterResult<MoltenEgg>();
        RegisterResult<ToxicEgg>();
        RegisterResult<FresnelLens>();
    }

    private static void RegisterResult<T>() where T : RelicModel
    {
        Results.Register<T>(static (T relic, Player player, List<CardCreationResult> cards) =>
            relic.ModifyMerchantCardCreationResults(player, cards));
    }

    /// <summary>Mirrors <see cref="Hook.ModifyMerchantCardPool"/>.</summary>
    public static IEnumerable<CardModel> ModifyMerchantCardPool(
        RunContext context,
        Player player,
        IEnumerable<CardModel> options)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            options = listener.ModifyMerchantCardPool(player, options);
        }

        return options;
    }

    /// <summary>Mirrors <see cref="Hook.ModifyMerchantCardRarity"/>.</summary>
    public static CardRarity ModifyMerchantCardRarity(RunContext context, Player player, CardRarity rarity)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            rarity = listener.ModifyMerchantCardRarity(player, rarity);
        }

        return rarity;
    }

    /// <summary>Mirrors <see cref="Hook.ModifyMerchantCardCreationResults"/>.</summary>
    public static void ModifyMerchantCardCreationResults(
        RunContext context,
        Player player,
        List<CardCreationResult> cards)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            Results.GetInvoker(listener)(listener, context, player, cards);
        }
    }
}
