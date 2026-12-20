using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using RandomForeseer.Data;
using RandomForeseer.OutOfCombat.Events;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat;

internal sealed class EventPredictionRegistry
{
    private readonly Dictionary<Type, Func<EventModel, EventOption, IReadOnlyList<IHoverTip>>> _predictors = [];

    public IEnumerable<Type> RegisteredTypes => _predictors.Keys;

    public void Register<TEvent>(Func<TEvent, EventOption, IReadOnlyList<IHoverTip>> predictor)
        where TEvent : EventModel
    {
        var eventType = typeof(TEvent);
        if (!_predictors.TryAdd(eventType, (eventModel, option) => predictor((TEvent)eventModel, option)))
        {
            Entry.Logger.Warn($"Duplicate event option prediction registration ignored: {eventType}");
        }
    }

    public bool TryPredict(EventModel eventModel, EventOption option, out IReadOnlyList<IHoverTip> hoverTips)
    {
        if (_predictors.TryGetValue(eventModel.GetType(), out var predictor))
        {
            try
            {
                hoverTips = predictor(eventModel, option);
                return true;
            }
            catch (Exception ex)
            {
                Entry.Logger.Error($"Event option prediction failed for {eventModel.Id} {option.TextKey}: {ex}");
                ModTelemetry.CaptureException(
                    ex,
                    "event_option_prediction",
                    "build_hover_tips",
                    new
                    {
                        Event = TelemetryContext.ForModel(eventModel),
                        Option = option.TextKey
                    });
            }
        }

        hoverTips = [];
        return false;
    }
}

internal static class EventOptionPrediction
{
    private static readonly EventPredictionRegistry Registry = CreateRegistry();

    public static IEnumerable<IGrouping<ActModel?, EventModel>> GroupSupportedEventsByAct()
    {
        var acts = ModelDb.Acts.ToArray();
        var sharedEvents = ModelDb.AllSharedEvents.ToHashSet();
        var actEvents = acts.ToDictionary(act => act, act => act.AllEvents.ToHashSet());

        return Registry.RegisteredTypes
            // Both mushroom options are event relics; their pickup effects use the common relic predictor.
            .Append(typeof(HungryForMushrooms))
            .Union(Runtime.RuntimeEventOptionPrediction.RegisteredTypes)
            .Select(type => ModelDb.GetById<EventModel>(ModelDb.GetId(type)))
            .OrderBy(eventModel => eventModel.Id.Entry, StringComparer.Ordinal)
            .GroupBy(GetExclusiveAct)
            .OrderBy(group => Array.IndexOf(acts, group.Key));

        ActModel? GetExclusiveAct(EventModel eventModel)
        {
            // The first three events check CurrentActIndex in IsAllowed. LanternKey forces Repy in act three.
            int? requiredIndex = eventModel switch
            {
                DollRoom or MuseumOfTorture or WelcomeToWongos => 1,
                WarHistorianRepy => 2,
                _ => null
            };
            var candidates = acts.Where(act =>
                (requiredIndex == null || act.Index == requiredIndex) &&
                (sharedEvents.Contains(eventModel) || actEvents[act].Contains(eventModel))).ToArray();
            return candidates is [var single] ? single : null;
        }
    }

    private static EventPredictionRegistry CreateRegistry()
    {
        var registry = new EventPredictionRegistry();

        registry.Register<AromaOfChaos>(AromaOfChaosPrediction.GetHoverTips);
        registry.Register<BattlewornDummy>(BattlewornDummyPrediction.GetHoverTips);
        registry.Register<BrainLeech>(BrainLeechPrediction.GetHoverTips);
        registry.Register<ColorfulPhilosophers>(ColorfulPhilosophersPrediction.GetHoverTips);
        registry.Register<DenseVegetation>(DenseVegetationPrediction.GetHoverTips);
        registry.Register<DollRoom>(DollRoomPrediction.GetHoverTips);
        registry.Register<EndlessConveyor>(EndlessConveyorPrediction.GetHoverTips);
        registry.Register<InfestedAutomaton>(InfestedAutomatonPrediction.GetHoverTips);
        registry.Register<LuminousChoir>(LuminousChoirPrediction.GetHoverTips);
        registry.Register<MorphicGrove>(MorphicGrovePrediction.GetHoverTips);
        registry.Register<MuseumOfTorture>(MuseumOfTorturePrediction.GetHoverTips);
        registry.Register<PotionCourier>(PotionCourierPrediction.GetHoverTips);
        registry.Register<PunchOff>(PunchOffPrediction.GetHoverTips);
        registry.Register<RanwidTheElder>(RanwidTheElderPrediction.GetHoverTips);
        registry.Register<Reflections>(ReflectionsPrediction.GetHoverTips);
        registry.Register<RoomFullOfCheese>(RoomFullOfCheesePrediction.GetHoverTips);
        registry.Register<RoundTeaParty>(RoundTeaPartyPrediction.GetHoverTips);
        registry.Register<SlipperyBridge>(SlipperyBridgePrediction.GetHoverTips);
        registry.Register<Symbiote>(SymbiotePrediction.GetHoverTips);
        registry.Register<TabletOfTruth>(TabletOfTruthPrediction.GetHoverTips);
        registry.Register<TheFutureOfPotions>(TheFutureOfPotionsPrediction.GetHoverTips);
        registry.Register<TheLegendsWereTrue>(TheLegendsWereTruePrediction.GetHoverTips);
        registry.Register<ThisOrThat>(ThisOrThatPrediction.GetHoverTips);
        registry.Register<TinkerTime>(TinkerTimePrediction.GetHoverTips);
        registry.Register<TrashHeap>(TrashHeapPrediction.GetHoverTips);
        registry.Register<Trial>(TrialPrediction.GetHoverTips);
        registry.Register<UnrestSite>(UnrestSitePrediction.GetHoverTips);
        registry.Register<WarHistorianRepy>(WarHistorianRepyPrediction.GetHoverTips);
        registry.Register<WaterfallOfObviousSecrets>(WaterfallOfObviousSecretsPrediction.GetHoverTips);
        registry.Register<WelcomeToWongos>(WelcomeToWongosPrediction.GetHoverTips);
        registry.Register<Wellspring>(WellspringPrediction.GetHoverTips);
        registry.Register<WhisperingHollow>(WhisperingHollowPrediction.GetHoverTips);
        registry.Register<WuppyInTrouble>(WuppyInTroublePrediction.GetHoverTips);

        return registry;
    }

    public static IReadOnlyList<IHoverTip> GetHoverTips(EventOption option)
    {
        if (option.IsLocked)
        {
            return [];
        }

        if (!EventOptionEventModelMap.TryGetEvent(option, out var eventModel) ||
            eventModel.Owner is not { } owner)
        {
            Entry.Logger.Warn($"Event option prediction skipped for {option.TextKey}: no event model or owner found");
            return [];
        }

        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled)
        {
            return [];
        }

        var eventEnabled = settings.AllowsEventOptionPrediction(eventModel.Id.Entry);
        if (eventEnabled && Runtime.RuntimeEventOptionPrediction.TryPredict(eventModel, option, out var runtimeTips))
        {
            return runtimeTips;
        }

        // Keep the complete original path together, including independent non-event relic previews.
        var tips = new List<IHoverTip>();

        var relic = option.Relic ?? eventModel switch
        {
            RelicTrader relicTrader => RelicTraderPrediction.GetReceivedRelic(relicTrader, option),
            MuseumOfTorture museum when option.TextKey == "MUSEUM_OF_TORTURE.pages.DISPLAY.options.TAKE" =>
                museum._offeredRelic,
            ThermaeNonupeipe thermae when option.TextKey == "THERMAE_NONUPEIPE.pages.INITIAL.options.DRINK_WATERS" =>
                thermae.DrinkRelic,
            _ => null
        };
        if (relic != null && (relic.Rarity != RelicRarity.Event || eventEnabled))
        {
            tips.AddRange(RelicPickupPrediction.GetHoverTips(owner, relic));
        }

        if (eventEnabled && Registry.TryPredict(eventModel, option, out var hoverTips))
        {
            tips.AddRange(hoverTips);
        }

        return tips;
    }
}

internal static class EventOptionEventModelMap
{
    private static readonly ConditionalWeakTable<EventOption, EventModel> EventModels = [];

    public static void Register(EventOption option, EventModel eventModel) =>
        EventModels.AddOrUpdate(option, eventModel);

    public static bool TryGetEvent(EventOption option, [NotNullWhen(true)] out EventModel? eventModel) =>
        EventModels.TryGetValue(option, out eventModel);
}
