using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Blitz;
using MegaCrit.Sts2.Core.Models.Modifiers;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors.Hooks;

/// <summary>Mirrors the card reward phases of <see cref="Hook"/>.</summary>
internal static class CardRewardHookMirrors
{
    private delegate CardCreationOptions CreationHook(
        AbstractModel listener,
        RunContext context,
        Player player,
        CardCreationOptions options);

    private delegate decimal UpgradeHook(
        AbstractModel listener,
        RunContext context,
        Player player,
        CardModel card,
        decimal odds);

    private delegate bool ResultHook(
        AbstractModel listener,
        RunContext context,
        Player player,
        List<CardCreationResult> cardRewardOptions,
        CardCreationOptions creationOptions);

    private delegate void AfterHook(AbstractModel listener, RunContext context);

    private static readonly MethodMirrorRegistry<CreationHook> Creation = MirrorRegistry.Define<CreationHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.ModifyCardRewardCreationOptions))!,
        static (_, _, _, options) => options);

    private static readonly MethodMirrorRegistry<CreationHook> CreationLate = MirrorRegistry.Define<CreationHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.ModifyCardRewardCreationOptionsLate))!,
        static (_, _, _, options) => options);

    private static readonly MethodMirrorRegistry<UpgradeHook> Upgrade = MirrorRegistry.Define<UpgradeHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.ModifyCardRewardUpgradeOdds))!,
        static (_, _, _, _, odds) => odds);

    private static readonly MethodMirrorRegistry<ResultHook> Results = MirrorRegistry.Define<ResultHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardRewardOptions))!,
        static (_, _, _, _, _) => false);

    private static readonly MethodMirrorRegistry<ResultHook> ResultsLate = MirrorRegistry.Define<ResultHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.TryModifyCardRewardOptionsLate))!,
        static (_, _, _, _, _) => false);

    private static readonly MethodMirrorRegistry<AfterHook> After = MirrorRegistry.Define<AfterHook>(
        typeof(AbstractModel).GetMethod(nameof(AbstractModel.AfterModifyingCardRewardOptions))!,
        static (_, _) => { });

    static CardRewardHookMirrors()
    {
        // These overrides only change the supplied options using the player's unlocked pools.
        RegisterCreation<BigGameHunter>();
        RegisterCreation<CharacterCards>();
        RegisterCreation<DingyRug>();
        RegisterCreation<PrismaticGem>();

        Results.Register<LastingCandy>(TryModifyCardRewardOptionsMirrors.HandleLastingCandy);

        // These overrides clone on the copied player's run. Reward cards are outside the deck.
        RegisterLate<FrozenEgg>();
        RegisterLate<MoltenEgg>();
        RegisterLate<ToxicEgg>();
        RegisterLate<SilverCrucible>();
        RegisterLate<LavaLamp>();
        RegisterLate<BlitzRunModel>();
        RegisterLate<Glitter>();
        RegisterLate<FresnelLens>();
        RegisterLate<SilkenTress>();
        RegisterLate<WingCharm>();

        RegisterAfter<SilverCrucible>();
        RegisterAfter<SilkenTress>();
    }

    private static void RegisterCreation<T>() where T : AbstractModel
    {
        Creation.Register<T>(static (T model, Player player, CardCreationOptions options) =>
            model.ModifyCardRewardCreationOptions(player, options));
    }

    private static void RegisterLate<T>() where T : AbstractModel
    {
        ResultsLate.Register<T>(static (
                T model,
                Player player,
                List<CardCreationResult> cardRewardOptions,
                CardCreationOptions creationOptions) =>
            model.TryModifyCardRewardOptionsLate(player, cardRewardOptions, creationOptions));
    }

    private static void RegisterAfter<T>() where T : RelicModel
    {
        // Both vanilla handlers only update the copied relic and return Task.CompletedTask.
        After.Register<T>(static (T relic, RunContext context) =>
        {
            var task = relic.AfterModifyingCardRewardOptions();
            if (!task.IsCompleted)
            {
                throw context.Unsupported($"Reward modifier {relic.Id} did not complete synchronously.");
            }

            task.GetAwaiter().GetResult();
        });
    }

    /// <summary>Mirrors <see cref="Hook.ModifyCardRewardCreationOptions"/>.</summary>
    public static CardCreationOptions ModifyCardRewardCreationOptions(
        RunContext context,
        Player player,
        CardCreationOptions options)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            options = Creation.GetInvoker(listener)(listener, context, player, options);
        }

        foreach (var listener in context.IterateHookListeners())
        {
            options = CreationLate.GetInvoker(listener)(listener, context, player, options);
        }

        return options;
    }

    /// <summary>Mirrors <see cref="Hook.ModifyCardRewardUpgradeOdds"/>.</summary>
    public static decimal ModifyCardRewardUpgradeOdds(
        RunContext context,
        Player player,
        CardModel card,
        decimal originalOdds)
    {
        var odds = originalOdds;
        foreach (var listener in context.IterateHookListeners())
        {
            odds = Upgrade.GetInvoker(listener)(listener, context, player, card, odds);
        }

        return odds;
    }

    /// <summary>Mirrors <see cref="Hook.TryModifyCardRewardOptions"/>.</summary>
    public static bool TryModifyCardRewardOptions(
        RunContext context,
        Player player,
        List<CardCreationResult> cardRewardOptions,
        CardCreationOptions creationOptions,
        out List<AbstractModel> modifiers)
    {
        modifiers = [];
        Apply(Results, modifiers);
        Apply(ResultsLate, modifiers);
        return modifiers.Count > 0;

        void Apply(MethodMirrorRegistry<ResultHook> registry, List<AbstractModel> applied)
        {
            foreach (var listener in context.IterateHookListeners())
            {
                var invoke = registry.GetInvoker(listener);
                if (invoke(listener, context, player, cardRewardOptions, creationOptions))
                {
                    applied.Add(listener);
                }
            }
        }
    }

    /// <summary>Mirrors <see cref="Hook.AfterModifyingCardRewardOptions"/>.</summary>
    public static void AfterModifyingCardRewardOptions(RunContext context, List<AbstractModel> modifiers)
    {
        foreach (var listener in context.IterateHookListeners())
        {
            if (modifiers.Contains(listener))
            {
                After.GetInvoker(listener)(listener, context);
            }
        }
    }
}
