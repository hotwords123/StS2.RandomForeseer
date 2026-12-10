using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Projection;
using RandomForeseer.InCombat.Simulation;
using STS2RitsuLib.Combat.HealthBars;

namespace RandomForeseer.InCombat.UI;

internal sealed class DamagePredictionHealthBarForecastSource : IHealthBarForecastSource
{
    public IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        return DamagePredictionHealthBarForecast.GetSegments(context);
    }
}

internal static class DamagePredictionHealthBarForecast
{
    private sealed class Forecast
    {
        public Dictionary<ForecastTiming, int> DamageByTiming { get; } = [];

        // Null delegates to the native preview. A projected poison hit can deal zero HP damage.
        public int? PoisonDamage { get; set; }
        public int? DoomAmount { get; set; }
    }

    private readonly record struct ForecastTiming(
        CombatSide Side,
        CombatPredictionPhase Phase,
        int Order);

    private static readonly Color PoisonLethalTextColor = new("76FF40");
    private static readonly Color PoisonOverlayColor = new("79C03C");
    private static readonly Color DoomLethalTextColor = new("FB8DFF");
    private static readonly Dictionary<Creature, Forecast> Forecasts = [];

    public static IEnumerable<HealthBarForecastSegment> GetSegments(HealthBarForecastContext context)
    {
        if (!Forecasts.TryGetValue(context.Creature, out var forecast))
        {
            yield break;
        }

        var settings = ModData.Settings;
        foreach (var ((side, phase, order), damage) in forecast.DamageByTiming)
        {
            var color = (side, phase) switch
            {
                (CombatSide.Enemy, _) => settings.EnemyTurnDamageHealthBarColorValue,
                (_, CombatPredictionPhase.TurnEnd) => settings.EndTurnDamageHealthBarColorValue,
                _ => settings.DamagePredictionHealthBarColorValue
            };
            var forecastPhase = phase switch
            {
                CombatPredictionPhase.TurnStart => HealthBarForecastPhase.TurnStart,
                CombatPredictionPhase.Action => HealthBarForecastPhase.Action,
                CombatPredictionPhase.TurnEnd => HealthBarForecastPhase.TurnEnd,
                _ => throw new InvalidOperationException($"Unexpected turn phase {phase}")
            };

            yield return new HealthBarForecastSegment(
                damage,
                color,
                HealthBarForecastGrowthDirection.FromRight,
                order,
                OverlayMaterial: null,
                Timing: new HealthBarForecastTiming(side, forecastPhase));
        }

        // The native segment requires a live PoisonPower, so supply a segment for newly applied poison.
        if (forecast.PoisonDamage > 0 && !context.Creature.HasPower<PoisonPower>())
        {
            yield return new HealthBarForecastSegment(
                forecast.PoisonDamage.Value,
                PoisonLethalTextColor,
                HealthBarForecastGrowthDirection.FromRight,
                Order: -1,
                OverlayMaterial: null,
                OverlaySelfModulate: PoisonOverlayColor,
                Timing: new HealthBarForecastTiming(context.Creature.Side, HealthBarForecastPhase.TurnStart));
        }

        // RitsuLib's left segment uses DoomForeground as its template. Both start at zero HP,
        // so project the total threshold and reuse the native shader and tint.
        var creature = context.Creature;
        if (forecast.DoomAmount > creature.GetPowerAmount<DoomPower>() &&
            NCombatRoom.Instance?.GetCreatureNode(creature)?._stateDisplay._healthBar._doomForeground is { } doom)
        {
            yield return new HealthBarForecastSegment(
                forecast.DoomAmount.Value,
                DoomLethalTextColor,
                HealthBarForecastGrowthDirection.FromLeft,
                order: 0,
                doom.Material,
                doom.SelfModulate,
                HealthBarForecastLeftOriginLayout.OverlapFromOrigin);
        }
    }

    public static int? GetPoisonDamage(Creature creature) => Forecasts.GetValueOrDefault(creature)?.PoisonDamage;

    /// <summary>
    /// Applies a damage projection to the shared combat-action/end-turn forecast surface.
    /// </summary>
    public static void Set(DamagePrediction? action, DamagePrediction? turnEnd)
    {
        var staleTargets = Forecasts.Keys.ToArray();
        Forecasts.Clear();

        AddPrediction(action);
        AddPrediction(turnEnd);
        RefreshHealthBars(staleTargets.Concat(Forecasts.Keys));
    }

    private static void AddPrediction(DamagePrediction? prediction)
    {
        if (prediction is null)
        {
            return;
        }

        foreach (var (target, detail) in prediction.ByTarget)
        {
            var forecast = Forecasts.GetValueOrDefault(target) ?? new Forecast();
            foreach (var entry in detail.Entries)
            {
                // Existing and predicted Doom already use the Doom segment.
                if (entry is { IsKillEffect: true, Source: DoomPower or EndOfDays })
                {
                    continue;
                }

                var damage = (int)entry.UnblockedDamage;
                var atOwnerTurnStart =
                    entry.TurnSide == target.Side && entry.TurnPhase == CombatPredictionPhase.TurnStart;
                if (atOwnerTurnStart && entry is { IsDamageLike: true, Source: PoisonPower })
                {
                    forecast.PoisonDamage = (forecast.PoisonDamage ?? 0) + damage;
                }
                else if (damage > 0)
                {
                    // Entries arrive in resolution order. Leave -1 for newly applied poison and 0 after native poison.
                    var order = atOwnerTurnStart && forecast.PoisonDamage is null ? -2 : 0;
                    var key = new ForecastTiming(entry.TurnSide, entry.TurnPhase, order);
                    forecast.DamageByTiming[key] = forecast.DamageByTiming.GetValueOrDefault(key) + damage;
                }
            }

            forecast.DoomAmount = detail.DoomAmount ?? forecast.DoomAmount;
            if (forecast is not { DamageByTiming.Count: 0, PoisonDamage: null, DoomAmount: null })
            {
                Forecasts[target] = forecast;
            }
        }
    }

    public static void Clear()
    {
        if (Forecasts.Count == 0)
        {
            return;
        }

        var staleTargets = Forecasts.Keys.ToList();
        Forecasts.Clear();
        RefreshHealthBars(staleTargets);
    }

    public static void RefreshActiveForecasts()
    {
        RefreshHealthBars(Forecasts.Keys);
    }

    private static void RefreshHealthBars(IEnumerable<Creature> targets)
    {
        HashSet<Creature> targetsSet = [.. targets];

        foreach (var creatureNode in NCombatRoom.Instance?.CreatureNodes ?? [])
        {
            if (targetsSet.Contains(creatureNode.Entity))
            {
                creatureNode.GetNodeOrNull<NCreatureStateDisplay>("%HealthBar")
                    ?.GetNodeOrNull<NHealthBar>("%HealthBar")
                    ?.RefreshValues();
            }
        }

        foreach (var childNode in NRun.Instance?.GlobalUi.MultiplayerPlayerContainer.GetChildren() ?? [])
        {
            if (childNode is NMultiplayerPlayerState playerStateNode &&
                targetsSet.Contains(playerStateNode.Player.Creature))
            {
                playerStateNode.GetNodeOrNull<NHealthBar>("%HealthBar")?.RefreshValues();
            }
        }
    }
}
