using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.Data;
using STS2RitsuLib.Combat.HealthBars;

namespace RandomForeseer.InCombat;

internal sealed class DamagePredictionHealthBarForecastSource : IHealthBarForecastSource
{
    public IEnumerable<HealthBarForecastSegment> GetHealthBarForecastSegments(HealthBarForecastContext context)
    {
        return DamagePredictionHealthBarForecast.GetSegments(context);
    }
}

internal static class DamagePredictionHealthBarForecast
{
    private readonly record struct Forecast(int Damage, int? PoisonDamage);

    private static readonly Dictionary<Creature, Forecast> Forecasts = [];

    public static IEnumerable<HealthBarForecastSegment> GetSegments(HealthBarForecastContext context)
    {
        return Forecasts.TryGetValue(context.Creature, out var forecast) && forecast.Damage > 0
            ? [new HealthBarForecastSegment(
                forecast.Damage,
                ModData.Settings.DamagePredictionHealthBarColorValue,
                HealthBarForecastGrowthDirection.FromRight,
                HealthBarForecastOrder.ForSideTurnEnd(context.Creature, CombatSide.Player))]
            : [];
    }

    public static int? GetPoisonDamage(Creature creature) => Forecasts.GetValueOrDefault(creature).PoisonDamage;

    /// <summary>
    /// Applies a damage projection to the shared combat-action/end-turn forecast surface.
    /// </summary>
    public static void Set(DamagePrediction prediction)
    {
        var staleTargets = Forecasts.Keys.ToArray();
        Forecasts.Clear();

        foreach (var target in prediction.Targets)
        {
            var damage = 0;
            int? poisonDamage = null;
            foreach (var line in target.DamageLines)
            {
                if (line.Source is PoisonPower)
                {
                    poisonDamage = (poisonDamage ?? 0) + (int)line.UnblockedDamage;
                }
                else
                {
                    damage += (int)line.UnblockedDamage;
                }
            }

            if (damage > 0 || poisonDamage != null)
            {
                Forecasts[target.Target] = new Forecast(damage, poisonDamage);
            }
        }

        RefreshHealthBars(staleTargets.Concat(Forecasts.Keys));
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
