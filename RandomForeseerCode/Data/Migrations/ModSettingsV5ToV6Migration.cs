using System.Text.Json.Nodes;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace RandomForeseer.Data.Migrations;

internal sealed class ModSettingsV5ToV6Migration : IMigration
{
    public int FromVersion => 5;

    public int ToVersion => 6;

    public bool Migrate(JsonObject data)
    {
        const string randomTargetAttack = "RandomTargetAttackPredictionEnabled";
        const string orbDamage = "OrbDamagePredictionEnabled";
        var randomTargetAttackEnabled = data.GetBoolean(randomTargetAttack) ?? true;
        var orbDamageEnabled = data.GetBoolean(orbDamage) ?? true;

        data.SetIfMissing(
            nameof(ModSettings.RandomTargetPredictionEnabled),
            randomTargetAttackEnabled || orbDamageEnabled);
        data.Remove(randomTargetAttack);
        data.Remove(orbDamage);

        return true;
    }
}
