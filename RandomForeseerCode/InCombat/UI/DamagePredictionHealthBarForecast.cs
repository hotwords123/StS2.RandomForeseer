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
    // Null delegates to the native preview. A projected poison hit can deal zero HP damage.
    private record struct Forecast(
        int ActionDamage,
        int EndTurnDamage,
        int EnemyTurnDamage,
        int? PoisonDamage,
        int? DoomAmount);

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
        var playerTurnEndOrder = HealthBarForecastOrder.ForSideTurnEnd(context.Creature, CombatSide.Player);
        if (forecast.ActionDamage > 0)
        {
            yield return new HealthBarForecastSegment(
                forecast.ActionDamage,
                settings.DamagePredictionHealthBarColorValue,
                HealthBarForecastGrowthDirection.FromRight,
                playerTurnEndOrder - 1);
        }

        if (forecast.EndTurnDamage > 0)
        {
            yield return new HealthBarForecastSegment(
                forecast.EndTurnDamage,
                settings.EndTurnDamageHealthBarColorValue,
                HealthBarForecastGrowthDirection.FromRight,
                playerTurnEndOrder);
        }

        // The native segment requires a live PoisonPower, so supply a segment for newly applied poison.
        if (forecast.PoisonDamage > 0 && !context.Creature.HasPower<PoisonPower>())
        {
            yield return new HealthBarForecastSegment(
                forecast.PoisonDamage.Value,
                PoisonLethalTextColor,
                HealthBarForecastGrowthDirection.FromRight,
                HealthBarForecastOrder.ForSideTurnStart(context.Creature, context.Creature.Side),
                overlayMaterial: null,
                overlaySelfModulate: PoisonOverlayColor);
        }

        if (forecast.EnemyTurnDamage > 0)
        {
            yield return new HealthBarForecastSegment(
                forecast.EnemyTurnDamage,
                settings.EnemyTurnDamageHealthBarColorValue,
                HealthBarForecastGrowthDirection.FromRight,
                HealthBarForecastOrder.ForSideTurnStart(context.Creature, CombatSide.Enemy));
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

    public static int? GetPoisonDamage(Creature creature) => Forecasts.GetValueOrDefault(creature).PoisonDamage;

    /// <summary>
    /// Applies a damage projection to the shared combat-action/end-turn forecast surface.
    /// </summary>
    public static void Set(DamagePrediction? action, DamagePrediction? turnEnd)
    {
        var staleTargets = Forecasts.Keys.ToArray();
        Forecasts.Clear();

        AddPrediction(action, isAction: true);
        AddPrediction(turnEnd, isAction: false);
        RefreshHealthBars(staleTargets.Concat(Forecasts.Keys));
    }

    private static void AddPrediction(DamagePrediction? prediction, bool isAction)
    {
        if (prediction is null)
        {
            return;
        }

        foreach (var (target, detail) in prediction.ByTarget)
        {
            var forecast = Forecasts.GetValueOrDefault(target);
            foreach (var entry in detail.Entries)
            {
                // Existing and predicted Doom already use the Doom segment.
                if (entry is { Type: DamagePredictionEntryType.Kill, Source: DoomPower or EndOfDays })
                {
                    continue;
                }

                var damage = (int)entry.UnblockedDamage;
                if (entry.Type.IsDamageLike() && entry.Source is PoisonPower)
                {
                    forecast.PoisonDamage = (forecast.PoisonDamage ?? 0) + damage;
                }
                else if (entry.TurnSide == CombatSide.Enemy)
                {
                    forecast.EnemyTurnDamage += damage;
                }
                else if (isAction)
                {
                    forecast.ActionDamage += damage;
                }
                else
                {
                    forecast.EndTurnDamage += damage;
                }
            }

            forecast.DoomAmount = detail.DoomAmount ?? forecast.DoomAmount;
            if (forecast != default)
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
