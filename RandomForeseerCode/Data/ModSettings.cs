using System.Text.Json.Serialization;
using STS2RitsuLib.Utils.Persistence.Migration;

namespace RandomForeseer.Data;

internal sealed class ModSettings
{
    public const int CurrentSchemaVersion = 7;

    public static ModSettings Default { get; } = new();

    [JsonPropertyName(ModDataVersion.SchemaVersionProperty)]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    // General settings
    public bool SingleplayerPredictionEnabled { get; set; } = true;
    public bool MultiplayerPredictionEnabled { get; set; } = true;
    public bool FairModeEnabled { get; set; } = true;

    // HoverTip presentation settings
    public PredictionDriftWarningLevel PredictionDriftWarningLevel { get; set; } =
        PredictionDriftWarningLevel.Reduced;
    public PredictionHoverTipOrder PredictionTextHoverTipOrder { get; set; } =
        PredictionHoverTipOrder.BeforeVanilla;
    public PredictionHoverTipOrder PredictionCardHoverTipOrder { get; set; } =
        PredictionHoverTipOrder.BeforeVanilla;
    public bool PredictionCardHoverTipSourceIconsEnabled { get; set; } = true;
    public string PredictionHoverTipPageKey { get; set; } = "Shift";

    // Compatibility settings
    public bool PredictBaseGameCardsOnly { get; set; }
    public bool InvokeBaseGameHookListenersOnly { get; set; }

    // Out-of-combat prediction settings
    public bool DeckTransformPredictionEnabled { get; set; } = true;
    public bool NextActPredictionEnabled { get; set; } = true;
    public bool BlitzMerchantPredictionEnabled { get; set; } = true;

    public bool EventOptionPredictionEnabled { get; set; } = true;
    public HashSet<string> DisabledEventOptionPredictions { get; set; } = [];

    public int SlipperyBridgeRerollPreviewCount
    {
        get => Math.Clamp(field, 1, 10);
        set => field = Math.Clamp(value, 1, 10);
    } = 5;
    public bool CrystalSphereClairvoyanceEnabled { get; set; } = true;

    public bool RelicPickupPredictionEnabled { get; set; } = true;
    public bool AncientRelicPickupPredictionEnabled { get; set; } = true;
    public bool MerchantRestockPredictionEnabled { get; set; } = true;
    public bool DriftwoodRerollPredictionEnabled { get; set; } = true;
    public int DriftwoodRerollPreviewCount
    {
        get => Math.Clamp(field, 1, 5);
        set => field = Math.Clamp(value, 1, 5);
    } = 3;
    public bool PaelsWingSacrificePredictionEnabled { get; set; } = true;
    public bool RestSitePredictionEnabled { get; set; } = true;

    // In-combat prediction triggers
    public bool CardPlayPredictionEnabled { get; set; } = true;
    public bool PredictAllCombatCards { get; set; }
    public bool PotionPredictionEnabled { get; set; } = true;
    public bool CombatTransformPredictionEnabled { get; set; } = true;

    public bool EndTurnPredictionEnabled { get; set; } = true;
    public bool EnemyAttackPredictionEnabled { get; set; } = true;

    public bool FrozenEyeEnabled { get; set; } = true;
    public bool ShufflePredictionEnabled { get; set; } = true;

    // Card effect prediction
    public CardGenerationPredictionMode CombatCardGenerationPredictionMode { get; set; } =
        CardGenerationPredictionMode.All;
    public bool CardDrawPredictionEnabled { get; set; } = true;
    public bool CombatCardSelectionPredictionEnabled { get; set; } = true;
    public bool CardHighlightSourceIconsEnabled { get; set; } = true;
    public bool CombatOrbGenerationPredictionEnabled { get; set; } = true;

    // Potion effect prediction
    public bool PotionCardGenerationPredictionEnabled { get; set; } = true;
    public bool PotionDrawPredictionEnabled { get; set; } = true;

    // Shared effect prediction
    public bool PotionGenerationPredictionEnabled { get; set; } = true;
    public bool AutoPlayFromDrawPilePredictionEnabled { get; set; } = true;
    public bool AutoHandEntryPredictionEnabled { get; set; } = true;

    // Resolution scope
    public bool InferCardOnPlayEffectsEnabled { get; set; } = true;
    public bool InferPotionOnUseEffectsEnabled { get; set; } = true;
    public bool ChainedCardEffectPredictionEnabled { get; set; } = true;
    public bool RandomTargetPredictionEnabled { get; set; } = true;

    // Damage prediction
    public bool CombatDamagePredictionEnabled { get; set; } = true;
    public string DamagePredictionHealthBarColor { get; set; } = "#E8C91A";
    public string EndTurnDamageHealthBarColor { get; set; } = "#F27F5C";
    public string EnemyTurnDamageHealthBarColor { get; set; } = "#9A2428";

    // End-turn prediction presentation
    public EndTurnPredictionDisplayMode EndTurnDamageIndicatorDisplayMode { get; set; } =
        EndTurnPredictionDisplayMode.Always;
    public int EndTurnDamageIndicatorOpacity
    {
        get => Math.Clamp(field, 10, 100);
        set => field = Math.Clamp(value, 10, 100);
    } = 50;
    public EndTurnPredictionDisplayMode EndTurnHealthBarForecastDisplayMode { get; set; } =
        EndTurnPredictionDisplayMode.Always;
    public bool EndTurnLethalGlowEnabled { get; set; } = true;
    public EndTurnPredictionDisplayMode EndTurnCardHighlightDisplayMode { get; set; } =
        EndTurnPredictionDisplayMode.Always;

    // Debug settings
    public bool DebugSettingsEnabled { get; set; }
    public bool EventDebugRerollEnabled { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter<CardGenerationPredictionMode>))]
internal enum CardGenerationPredictionMode
{
    Off,
    NonRandomOnly,
    RandomOnly,
    All
}

[JsonConverter(typeof(JsonStringEnumConverter<EndTurnPredictionDisplayMode>))]
internal enum EndTurnPredictionDisplayMode
{
    Off,
    ButtonHover,
    Always
}

[JsonConverter(typeof(JsonStringEnumConverter<PredictionDriftWarningLevel>))]
internal enum PredictionDriftWarningLevel
{
    Off,
    Reduced,
    All
}

[JsonConverter(typeof(JsonStringEnumConverter<PredictionHoverTipOrder>))]
internal enum PredictionHoverTipOrder
{
    BeforeVanilla,
    AfterVanilla
}
