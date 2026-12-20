using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;
using RandomForeseer.OutOfCombat.Events;
using RandomForeseer.Runtime.Run;
using RandomForeseer.Runtime.Run.Mirrors;

namespace RandomForeseer.OutOfCombat.Runtime;

internal static class RuntimeEventOptionPrediction
{
    private static readonly RuntimeEventPredictionRegistry Registry = CreateRegistry();

    public static IEnumerable<Type> RegisteredTypes => Registry.RegisteredTypes;

    public static bool TryPredict(
        EventModel source,
        EventOption option,
        [NotNullWhen(true)] out IReadOnlyList<IHoverTip>? tips)
    {
        // Until pickup effects run in this context, leave the whole relic option to the original path.
        if (option.Relic != null || !Registry.TryResolve(source, option.TextKey, out var handler))
        {
            tips = null;
            return false;
        }

        return RunPrediction.TryWithRuntime<IReadOnlyList<IHoverTip>>(
            source.Owner!.RunState,
            "event_option_prediction",
            option.TextKey,
            context => handler(context, context.CopyEvent(source), context.CopyEventOption(option)),
            out tips);
    }

    private static RuntimeEventPredictionRegistry CreateRegistry()
    {
        var registry = new RuntimeEventPredictionRegistry();

        registry.Register<BrainLeech>(
            "BRAIN_LEECH.pages.INITIAL.options.SHARE_KNOWLEDGE",
            static (context, leech, _) => CreateForReward(
                context,
                leech,
                leech.DynamicVars["FromCardChoiceCount"].IntValue,
                CardCreationOptions.ForNonCombatWithDefaultOdds([leech.Owner!.Character.CardPool])));
        registry.Register<BrainLeech>("BRAIN_LEECH.pages.INITIAL.options.RIP", Rip);

        registry.Register<ColorfulPhilosophers>(
            static key => key.StartsWith(EventCardRewardOptions.PhilosopherPrefix, StringComparison.Ordinal),
            OfferPhilosopherRewards);

        registry.Register<EndlessConveyor>(
            "ENDLESS_CONVEYOR.pages.ALL.options.FRIED_EEL",
            static (context, conveyor, _) => CreateForReward(
                context,
                conveyor,
                1,
                CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()])));

        registry.Register<InfestedAutomaton>(
            "INFESTED_AUTOMATON.pages.INITIAL.options.STUDY",
            static (context, automaton, _) => CreateForReward(
                context,
                automaton,
                1,
                CardCreationOptions.ForNonCombatWithDefaultOdds(
                    [automaton.Owner!.Character.CardPool],
                    card => card.Type == CardType.Power)));
        registry.Register<InfestedAutomaton>(
            "INFESTED_AUTOMATON.pages.INITIAL.options.TOUCH_CORE",
            static (context, automaton, _) => CreateForReward(
                context,
                automaton,
                1,
                CardCreationOptions.ForNonCombatWithDefaultOdds(
                        [automaton.Owner!.Character.CardPool],
                        card => card.EnergyCost is { Canonical: 0, CostsX: false })
                    .WithFlags(CardCreationFlags.NoCardPoolModifications)));

        registry.Register<RoomFullOfCheese>(
            "ROOM_FULL_OF_CHEESE.pages.INITIAL.options.GORGE",
            static (context, room, _) => CreateForReward(
                context,
                room,
                8,
                CardCreationOptions.ForNonCombatWithUniformOdds(
                        [room.Owner!.Character.CardPool],
                        card => card.Rarity == CardRarity.Common)
                    .WithFlags(CardCreationFlags.NoRarityModification)));

        registry.Register<TheFutureOfPotions>("THE_FUTURE_OF_POTIONS.pages.INITIAL.options.POTION", Trade);
        registry.Register<Trial>("TRIAL.pages.NONDESCRIPT.options.GUILTY", NondescriptGuilty);

        registry.Register<WaterfallOfObviousSecrets>(
            "WATERFALL_OF_OBVIOUS_SECRETS.pages.ENTER.options.NEGOTIATE",
            static (context, waterfall, _) => CreateForReward(
                context,
                waterfall,
                1,
                new CardCreationOptions(
                        [waterfall.Owner!.Character.CardPool],
                        CardCreationSource.Other,
                        CardRarityOddsType.Uniform,
                        card => card.Rarity == CardRarity.Rare)
                    .WithFlags(CardCreationFlags.NoUpgradeRoll)));

        return registry;
    }

    // Direct CardFactory calls do not add the IsCardReward flag.
    private static IReadOnlyList<IHoverTip> CreateForReward(
        RunContext context,
        EventModel eventModel,
        int count,
        CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, eventModel.Owner!, count, options);
        return [.. cards.Select(result => result.Card).ToPredictionHoverTips()];
    }

    private static IReadOnlyList<IHoverTip> Rip(RunContext context, BrainLeech leech, EventOption _)
    {
        var player = leech.Owner!;
        var count = leech.DynamicVars["RewardCount"].IntValue;

        // Each reward is offered on its own page before the next one is created.
        List<Reward> rewards = [];
        for (var i = 0; i < count; i++)
        {
            var reward = CardRewardMirrors.Create(context, EventCardRewardOptions.BrainLeechRip(), 3, player);
            rewards.AddRange(RewardsCmdMirrors.OfferCustom(context, player, [reward]));
        }

        return BundleTips(rewards);
    }

    private static IReadOnlyList<IHoverTip> OfferPhilosopherRewards(
        RunContext context,
        ColorfulPhilosophers philosophers,
        EventOption option)
    {
        var player = philosophers.Owner!;
        var count = philosophers.DynamicVars.Cards.IntValue;
        List<Reward> rewards = [];
        foreach (var options in EventCardRewardOptions.PhilosopherRewards(player, option.TextKey))
        {
            rewards.Add(CardRewardMirrors.Create(context, options, count, player));
        }

        return rewards.Count == 0 ? [] : BundleTips(RewardsCmdMirrors.OfferCustom(context, player, rewards));
    }

    private static IReadOnlyList<IHoverTip> Trade(
        RunContext context,
        TheFutureOfPotions future,
        EventOption option)
    {
        var options = EventCardRewardOptions.PotionTrade(future, option);
        if (options == null)
        {
            return [];
        }

        var player = future.Owner!;
        var reward = CardRewardMirrors.Create(context, options, 3, player);
        reward.AfterGenerated += () =>
        {
            foreach (var card in reward.Cards)
            {
                CardCmd.Upgrade(card);
            }
        };

        var page = RewardsCmdMirrors.OfferCustom(context, player, [reward]);
        return [.. page.OfType<CardReward>().SelectMany(r => r.Cards).ToPredictionHoverTips()];
    }

    private static IReadOnlyList<IHoverTip> NondescriptGuilty(RunContext context, Trial trial, EventOption _)
    {
        var player = trial.Owner!;
        List<Reward> rewards = [];
        for (var i = 0; i < 2; i++)
        {
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool]);
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        return BundleTips(RewardsCmdMirrors.OfferCustom(context, player, rewards));
    }

    private static IReadOnlyList<IHoverTip> BundleTips(IEnumerable<Reward> rewards)
    {
        var bundles = rewards.OfType<CardReward>().Select(reward => reward.Cards.ToArray());
        return [.. bundles.ToPredictionCardBundleHoverTips()];
    }
}

internal sealed class RuntimeEventPredictionRegistry
{
    /// <summary>The event and option belong to the context. Use the event's owner for simulation.</summary>
    public delegate IReadOnlyList<IHoverTip> Handler<in TEvent>(
        RunContext context,
        TEvent eventModel,
        EventOption option) where TEvent : EventModel;

    private readonly Dictionary<Type, List<Registration>> _registrations = [];

    public IEnumerable<Type> RegisteredTypes => _registrations.Keys;

    public void Register<TEvent>(string key, Handler<TEvent> handler) where TEvent : EventModel =>
        Register(textKey => textKey == key, handler);

    public void Register<TEvent>(Predicate<string> matches, Handler<TEvent> handler) where TEvent : EventModel
    {
        if (!_registrations.TryGetValue(typeof(TEvent), out var registrations))
        {
            registrations = [];
            _registrations.Add(typeof(TEvent), registrations);
        }

        registrations.Add(new Registration(
            matches,
            (context, eventModel, option) => handler(context, (TEvent)eventModel, option)));
    }

    public bool TryResolve(
        EventModel source,
        string key,
        [NotNullWhen(true)] out Handler<EventModel>? handler)
    {
        if (_registrations.TryGetValue(source.GetType(), out var registrations) &&
            registrations.FirstOrDefault(candidate => candidate.Matches(key)) is { } match)
        {
            handler = match.Predict;
            return true;
        }

        handler = null;
        return false;
    }

    private sealed record Registration(Predicate<string> Matches, Handler<EventModel> Predict);
}
