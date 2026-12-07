using System.Text.Json.Nodes;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace RandomForeseer.Data.Migrations;

internal sealed class ModSettingsV4ToV5Migration : IMigration
{
    public int FromVersion => 4;

    public int ToVersion => 5;

    public bool Migrate(JsonObject data)
    {
        const string indicator = nameof(ModSettings.EndTurnDamageIndicatorDisplayMode);
        const string forecast = nameof(ModSettings.EndTurnHealthBarForecastDisplayMode);

        if (IsMissingOrMode(data, indicator, nameof(EndTurnPredictionDisplayMode.ButtonHover)) &&
            IsMissingOrMode(data, forecast, nameof(EndTurnPredictionDisplayMode.Always)))
        {
            data[indicator] = nameof(EndTurnPredictionDisplayMode.Always);
        }

        return true;
    }

    private static bool IsMissingOrMode(JsonObject data, string key, string name)
    {
        if (!data.TryGetPropertyValue(key, out var node))
        {
            return true;
        }

        return node is JsonValue value &&
               value.TryGetValue<string>(out var mode) &&
               string.Equals(mode, name, StringComparison.OrdinalIgnoreCase);
    }
}
