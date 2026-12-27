using System.Diagnostics.CodeAnalysis;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Events;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;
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
        // Options with an explicit relic still use the independent pickup preview.
        if (option.Relic != null || !Registry.TryResolve(source, option.TextKey, out var handler))
        {
            tips = null;
            return false;
        }

        return RunPrediction.TryWithRuntime(
            source.Owner!.RunState,
            "event_option_prediction",
            option.TextKey,
            context =>
            {
                var eventModel = context.CopyEvent(source);
                var copiedOption = context.CopyEventOption(option);
                using (context.BeginAction(eventModel, PredictionActionKind.EventOption))
                {
                    handler(context, eventModel, copiedOption);
                }

                var visible = context.RunHistory.GetVisibleHistory(ModData.Settings.FairModeEnabled);
                return RunPredictionProjector.Project(visible.Where(ShouldShowEffect), rootRelic: copiedOption.Relic);
            },
            out tips);
    }

    private static bool ShouldShowEffect(RunPredictionHistoryEntry entry)
    {
        // The grant belongs to the event. Only its AfterObtained subtree follows the pickup setting.
        var pickup = entry.Trace?.Ancestors().FirstOrDefault(static frame =>
            frame.Parent?.Invocation.Action == PredictionActionKind.EventOption &&
            frame.Invocation.Method?.Name == nameof(RelicModel.AfterObtained));
        return pickup?.Source is not RelicModel relic || RelicPickupPrediction.IsPredictionEnabled(relic);
    }

    private static RuntimeEventPredictionRegistry CreateRegistry()
    {
        var registry = new RuntimeEventPredictionRegistry();

        registry.Register<BrainLeech>(
            "BRAIN_LEECH.pages.INITIAL.options.SHARE_KNOWLEDGE",
            static (context, leech, _) => GenerateChoices(
                context,
                leech,
                leech.DynamicVars["FromCardChoiceCount"].IntValue,
                new CardSelectorPrefs(new LocString("", ""), 1),
                CardCreationOptions.ForNonCombatWithDefaultOdds([leech.Owner!.Character.CardPool])));
        registry.Register<BrainLeech>("BRAIN_LEECH.pages.INITIAL.options.RIP", Rip);

        registry.Register<ColorfulPhilosophers>(
            static key => key.StartsWith(EventCardRewardOptions.PhilosopherPrefix, StringComparison.Ordinal),
            OfferPhilosopherRewards);

        registry.Register<EndlessConveyor>(
            "ENDLESS_CONVEYOR.pages.ALL.options.FRIED_EEL",
            static (context, conveyor, _) => GenerateAndAddToDeck(
                context,
                conveyor,
                CardCreationOptions.ForNonCombatWithDefaultOdds([ModelDb.CardPool<ColorlessCardPool>()])));

        registry.Register<InfestedAutomaton>(
            "INFESTED_AUTOMATON.pages.INITIAL.options.STUDY",
            static (context, automaton, _) => GenerateAndAddToDeck(
                context,
                automaton,
                CardCreationOptions.ForNonCombatWithDefaultOdds(
                    [automaton.Owner!.Character.CardPool],
                    card => card.Type == CardType.Power)));
        registry.Register<InfestedAutomaton>(
            "INFESTED_AUTOMATON.pages.INITIAL.options.TOUCH_CORE",
            static (context, automaton, _) => GenerateAndAddToDeck(
                context,
                automaton,
                CardCreationOptions.ForNonCombatWithDefaultOdds(
                        [automaton.Owner!.Character.CardPool],
                        card => card.EnergyCost is { Canonical: 0, CostsX: false })
                    .WithFlags(CardCreationFlags.NoCardPoolModifications)));

        registry.Register<LuminousChoir>("LUMINOUS_CHOIR.pages.INITIAL.options.OFFER_TRIBUTE", ObtainRandomRelic);
        registry.Register<MuseumOfTorture>("MUSEUM_OF_TORTURE.pages.DISPLAY.options.TAKE", TakeRelic);

        // Ranwid already chose the potion and relic when building the options. Their identities
        // live in OnChosen closures, which are omitted from the copy. Leave all three payments
        // unapplied until a draw or pickup depends on the gold, inventory or listeners removed.
        registry.Register<RanwidTheElder>(RanwidTheElder._potionChoiceKey, ObtainRandomRelic);
        registry.Register<RanwidTheElder>("RANWID_THE_ELDER.pages.INITIAL.options.GOLD", ObtainRandomRelic);
        registry.Register<RanwidTheElder>(
            RanwidTheElder._relicChoiceKey,
            static (context, ranwid, _) => ObtainRandomRelics(context, ranwid, 2));

        registry.Register<RoomFullOfCheese>(
            "ROOM_FULL_OF_CHEESE.pages.INITIAL.options.GORGE",
            static (context, room, _) => GenerateChoices(
                context,
                room,
                8,
                new CardSelectorPrefs(new LocString("", ""), 2),
                CardCreationOptions.ForNonCombatWithUniformOdds(
                        [room.Owner!.Character.CardPool],
                        card => card.Rarity == CardRarity.Common)
                    .WithFlags(CardCreationFlags.NoRarityModification)));

        // PickFight leads straight to ContinueFight without rolling the event RNG.
        registry.Register<RoundTeaParty>("ROUND_TEA_PARTY.pages.INITIAL.options.PICK_FIGHT", ObtainRandomRelic);
        registry.Register<RoundTeaParty>("ROUND_TEA_PARTY.pages.PICK_FIGHT.options.CONTINUE_FIGHT", ObtainRandomRelic);

        registry.Register<TheFutureOfPotions>("THE_FUTURE_OF_POTIONS.pages.INITIAL.options.POTION", Trade);
        registry.Register<ThisOrThat>("THIS_OR_THAT.pages.INITIAL.options.ORNATE", ObtainRandomRelic);
        registry.Register<TrashHeap>("TRASH_HEAP.pages.INITIAL.options.DIVE_IN", DiveIn);
        registry.Register<Trial>("TRIAL.pages.MERCHANT.options.GUILTY", MerchantGuilty);
        registry.Register<Trial>("TRIAL.pages.NONDESCRIPT.options.GUILTY", NondescriptGuilty);
        registry.Register<UnrestSite>("UNREST_SITE.pages.INITIAL.options.KILL", ObtainRandomRelic);

        registry.Register<WaterfallOfObviousSecrets>(
            "WATERFALL_OF_OBVIOUS_SECRETS.pages.ENTER.options.BEAT_UP",
            ObtainRandomRelic);
        registry.Register<WaterfallOfObviousSecrets>(
            "WATERFALL_OF_OBVIOUS_SECRETS.pages.ENTER.options.NEGOTIATE",
            static (context, waterfall, _) => GenerateAndAddToDeck(
                context,
                waterfall,
                new CardCreationOptions(
                        [waterfall.Owner!.Character.CardPool],
                        CardCreationSource.Other,
                        CardRarityOddsType.Uniform,
                        card => card.Rarity == CardRarity.Rare)
                    .WithFlags(CardCreationFlags.NoUpgradeRoll)));

        registry.Register<WelcomeToWongos>("WELCOME_TO_WONGOS.pages.INITIAL.options.BARGAIN_BIN", BuyBargainBin);

        return registry;
    }

    private static void ObtainRandomRelic(RunContext context, EventModel eventModel, EventOption _) =>
        ObtainRandomRelics(context, eventModel, 1);

    private static void ObtainRandomRelics(RunContext context, EventModel eventModel, int count)
    {
        var player = eventModel.Owner!;
        for (var i = 0; i < count; i++)
        {
            // Finish each pickup before drawing the next relic from the same run.
            var relic = RelicFactoryMirrors.PullNextRelicFromFront(context, player, eventModel.Rng);
            RelicCmdMirrors.Obtain(context, relic.ToMutable(), player);
        }
    }

    /// <summary>Mirrors <see cref="MuseumOfTorture.TakeRelic"/>.</summary>
    private static void TakeRelic(RunContext context, MuseumOfTorture museum, EventOption option)
    {
        var player = museum.Owner!;
        var relic = RelicCmdMirrors.Obtain(context, museum._offeredRelic.ToMutable(), player);
        RandomCurses.AddToDeck(context, player, 1);

        // ViewDisplay already shows this relic's tip without setting EventOption.Relic.
        option.WithRelic(relic);
    }

    private static void GenerateAndAddToDeck(RunContext context, EventModel eventModel, CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, eventModel.Owner!, 1, options);
        if (cards.Count > 0)
        {
            CardPileCmdMirrors.AddToDeck(context, cards[0].Card, isRandom: true);
        }
    }

    private static void GenerateChoices(
        RunContext context,
        EventModel eventModel,
        int count,
        CardSelectorPrefs prefs,
        CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, eventModel.Owner!, count, options);
        CardSelectCmdMirrors.FromSimpleGridForRewards(context, cards, prefs);
    }

    private static void Rip(RunContext context, BrainLeech leech, EventOption _)
    {
        var player = leech.Owner!;
        var count = leech.DynamicVars["RewardCount"].IntValue;

        // Each reward is offered on its own page before the next one is created.
        for (var i = 0; i < count; i++)
        {
            var reward = CardRewardMirrors.Create(context, EventCardRewardOptions.BrainLeechRip(), 3, player);
            RewardsCmdMirrors.OfferCustom(context, player, [reward]);
        }
    }

    private static void OfferPhilosopherRewards(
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

        if (rewards.Count > 0)
        {
            RewardsCmdMirrors.OfferCustom(context, player, rewards);
        }
    }

    private static void Trade(RunContext context, TheFutureOfPotions future, EventOption option)
    {
        var options = EventCardRewardOptions.PotionTrade(future, option);
        if (options == null)
        {
            return;
        }

        var player = future.Owner!;
        var reward = CardRewardMirrors.Create(context, options, 3, player);
        reward.AfterGenerated += () =>
        {
            foreach (var card in reward.Cards)
            {
                CardCmdMirrors.Upgrade(context, card);
            }
        };

        RewardsCmdMirrors.OfferCustom(context, player, [reward]);
    }

    private static void DiveIn(RunContext context, TrashHeap trashHeap, EventOption _)
    {
        var relic = trashHeap.Rng.NextItem(TrashHeap.Relics)!;
        RelicCmdMirrors.Obtain(context, relic.ToMutable(), trashHeap.Owner!);
    }

    private static void BuyBargainBin(RunContext context, WelcomeToWongos wongos, EventOption _)
    {
        var player = wongos.Owner!;
        var relic = RelicFactoryMirrors.PullNextRelicFromFront(
            context,
            player,
            RelicRarity.Common,
            static relic => relic.IsAllowedInShops);
        RelicCmdMirrors.Obtain(context, relic.ToMutable(), player);
    }

    private static void MerchantGuilty(RunContext context, Trial trial, EventOption _)
    {
        CardPileCmdMirrors.AddCurseToDeck<Regret>(context, trial.Owner!);
        ObtainRandomRelics(context, trial, 2);
    }

    private static void NondescriptGuilty(RunContext context, Trial trial, EventOption _)
    {
        var player = trial.Owner!;
        List<Reward> rewards = [];
        for (var i = 0; i < 2; i++)
        {
            var options = CardCreationOptions.ForNonCombatWithDefaultOdds([player.Character.CardPool]);
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }
}

internal sealed class RuntimeEventPredictionRegistry
{
    /// <summary>Simulates a choice on the copied event and option. The entry point projects the resulting history.</summary>
    /// <remarks>Use <see cref="EventOption.WithRelic(RelicModel)"/> on the copy to omit an already displayed relic.</remarks>
    public delegate void Handler<in TEvent>(RunContext context, TEvent eventModel, EventOption option)
        where TEvent : EventModel;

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
