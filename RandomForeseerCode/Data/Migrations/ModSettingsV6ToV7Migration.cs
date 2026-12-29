using System.Text.Json.Nodes;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace RandomForeseer.Data.Migrations;

internal sealed class ModSettingsV6ToV7Migration : IMigration
{
    public int FromVersion => 6;

    public int ToVersion => 7;

    public bool Migrate(JsonObject data)
    {
        const string legacyName = "CombatCardGenerationPredictionEnabled";
        var mode = data.GetBoolean(legacyName) == false
            ? CardGenerationPredictionMode.NonRandomOnly
            : CardGenerationPredictionMode.All;
        data.SetIfMissing(nameof(ModSettings.CombatCardGenerationPredictionMode), JsonValue.Create(mode.ToString()));
        data.Remove(legacyName);
        return true;
    }
}
