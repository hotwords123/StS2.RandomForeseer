using RandomForeseer.Data;
using STS2RitsuLib.Settings;

namespace RandomForeseer.Settings;

internal static class SettingsUiBindings
{
    // General settings
    public static IModSettingsValueBinding<bool> SingleplayerPredictionEnabled { get; } =
        Binding(s => s.SingleplayerPredictionEnabled, (s, v) => s.SingleplayerPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> MultiplayerPredictionEnabled { get; } =
        Binding(s => s.MultiplayerPredictionEnabled, (s, v) => s.MultiplayerPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> FairModeEnabled { get; } =
        Binding(s => s.FairModeEnabled, (s, v) => s.FairModeEnabled = v);

    // HoverTip presentation settings
    public static IModSettingsValueBinding<PredictionDriftWarningLevel> PredictionDriftWarningLevel { get; } =
        Binding(s => s.PredictionDriftWarningLevel, (s, v) => s.PredictionDriftWarningLevel = v);

    public static IModSettingsValueBinding<PredictionHoverTipOrder> PredictionTextHoverTipOrder { get; } =
        Binding(s => s.PredictionTextHoverTipOrder, (s, v) => s.PredictionTextHoverTipOrder = v);

    public static IModSettingsValueBinding<PredictionHoverTipOrder> PredictionCardHoverTipOrder { get; } =
        Binding(s => s.PredictionCardHoverTipOrder, (s, v) => s.PredictionCardHoverTipOrder = v);

    public static IModSettingsValueBinding<bool> PredictionCardHoverTipSourceIconsEnabled { get; } =
        Binding(s => s.PredictionCardHoverTipSourceIconsEnabled, (s, v) => s.PredictionCardHoverTipSourceIconsEnabled = v);

    public static IModSettingsValueBinding<string> PredictionHoverTipPageKey { get; } =
        Binding(s => s.PredictionHoverTipPageKey, (s, v) => s.PredictionHoverTipPageKey = v);

    // Compatibility settings
    public static IModSettingsValueBinding<bool> PredictBaseGameCardsOnly { get; } =
        Binding(s => s.PredictBaseGameCardsOnly, (s, v) => s.PredictBaseGameCardsOnly = v);

    public static IModSettingsValueBinding<bool> InvokeBaseGameHookListenersOnly { get; } =
        Binding(s => s.InvokeBaseGameHookListenersOnly, (s, v) => s.InvokeBaseGameHookListenersOnly = v);

    // Out-of-combat prediction settings
    public static IModSettingsValueBinding<bool> DeckTransformPredictionEnabled { get; } =
        Binding(s => s.DeckTransformPredictionEnabled, (s, v) => s.DeckTransformPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> NextActPredictionEnabled { get; } =
        Binding(s => s.NextActPredictionEnabled, (s, v) => s.NextActPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> BlitzMerchantPredictionEnabled { get; } =
        Binding(s => s.BlitzMerchantPredictionEnabled, (s, v) => s.BlitzMerchantPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> EventOptionPredictionEnabled { get; } =
        Binding(s => s.EventOptionPredictionEnabled, (s, v) => s.EventOptionPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> ForEventOptionPrediction(string eventId) => Binding(
        settings => !settings.DisabledEventOptionPredictions.Contains(eventId),
        (settings, enabled) =>
        {
            if (enabled)
            {
                settings.DisabledEventOptionPredictions.Remove(eventId);
            }
            else
            {
                settings.DisabledEventOptionPredictions.Add(eventId);
            }
        });

    public static IModSettingsValueBinding<int> SlipperyBridgeRerollPreviewCount { get; } =
        Binding(s => s.SlipperyBridgeRerollPreviewCount, (s, v) => s.SlipperyBridgeRerollPreviewCount = v);

    public static IModSettingsValueBinding<bool> CrystalSphereClairvoyanceEnabled { get; } =
        Binding(s => s.CrystalSphereClairvoyanceEnabled, (s, v) => s.CrystalSphereClairvoyanceEnabled = v);

    public static IModSettingsValueBinding<bool> RelicPickupPredictionEnabled { get; } =
        Binding(s => s.RelicPickupPredictionEnabled, (s, v) => s.RelicPickupPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> AncientRelicPickupPredictionEnabled { get; } =
        Binding(s => s.AncientRelicPickupPredictionEnabled, (s, v) => s.AncientRelicPickupPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> MerchantRestockPredictionEnabled { get; } =
        Binding(s => s.MerchantRestockPredictionEnabled, (s, v) => s.MerchantRestockPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> DriftwoodRerollPredictionEnabled { get; } =
        Binding(s => s.DriftwoodRerollPredictionEnabled, (s, v) => s.DriftwoodRerollPredictionEnabled = v);

    public static IModSettingsValueBinding<int> DriftwoodRerollPreviewCount { get; } =
        Binding(s => s.DriftwoodRerollPreviewCount, (s, v) => s.DriftwoodRerollPreviewCount = v);

    public static IModSettingsValueBinding<bool> PaelsWingSacrificePredictionEnabled { get; } =
        Binding(s => s.PaelsWingSacrificePredictionEnabled, (s, v) => s.PaelsWingSacrificePredictionEnabled = v);

    public static IModSettingsValueBinding<bool> RestSitePredictionEnabled { get; } =
        Binding(s => s.RestSitePredictionEnabled, (s, v) => s.RestSitePredictionEnabled = v);

    // In-combat prediction triggers
    public static IModSettingsValueBinding<bool> CardPlayPredictionEnabled { get; } =
        Binding(s => s.CardPlayPredictionEnabled, (s, v) => s.CardPlayPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> PredictAllCombatCards { get; } =
        Binding(s => s.PredictAllCombatCards, (s, v) => s.PredictAllCombatCards = v);

    public static IModSettingsValueBinding<bool> PotionPredictionEnabled { get; } =
        Binding(s => s.PotionPredictionEnabled, (s, v) => s.PotionPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> CombatTransformPredictionEnabled { get; } =
        Binding(s => s.CombatTransformPredictionEnabled, (s, v) => s.CombatTransformPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> EndTurnPredictionEnabled { get; } =
        Binding(s => s.EndTurnPredictionEnabled, (s, v) => s.EndTurnPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> EnemyAttackPredictionEnabled { get; } =
        Binding(s => s.EnemyAttackPredictionEnabled, (s, v) => s.EnemyAttackPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> FrozenEyeEnabled { get; } =
        Binding(s => s.FrozenEyeEnabled, (s, v) => s.FrozenEyeEnabled = v);

    public static IModSettingsValueBinding<bool> ShufflePredictionEnabled { get; } =
        Binding(s => s.ShufflePredictionEnabled, (s, v) => s.ShufflePredictionEnabled = v);

    // Card effect prediction
    public static IModSettingsValueBinding<CardGenerationPredictionMode> CombatCardGenerationPredictionMode { get; } =
        Binding(s => s.CombatCardGenerationPredictionMode, (s, v) => s.CombatCardGenerationPredictionMode = v);

    public static IModSettingsValueBinding<bool> CardDrawPredictionEnabled { get; } =
        Binding(s => s.CardDrawPredictionEnabled, (s, v) => s.CardDrawPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> CombatCardSelectionPredictionEnabled { get; } =
        Binding(s => s.CombatCardSelectionPredictionEnabled, (s, v) => s.CombatCardSelectionPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> CardHighlightSourceIconsEnabled { get; } =
        Binding(s => s.CardHighlightSourceIconsEnabled, (s, v) => s.CardHighlightSourceIconsEnabled = v);

    public static IModSettingsValueBinding<bool> CombatOrbGenerationPredictionEnabled { get; } =
        Binding(s => s.CombatOrbGenerationPredictionEnabled, (s, v) => s.CombatOrbGenerationPredictionEnabled = v);

    // Potion effect prediction
    public static IModSettingsValueBinding<bool> PotionCardGenerationPredictionEnabled { get; } =
        Binding(s => s.PotionCardGenerationPredictionEnabled, (s, v) => s.PotionCardGenerationPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> PotionDrawPredictionEnabled { get; } =
        Binding(s => s.PotionDrawPredictionEnabled, (s, v) => s.PotionDrawPredictionEnabled = v);

    // Shared effect prediction
    public static IModSettingsValueBinding<bool> PotionGenerationPredictionEnabled { get; } =
        Binding(s => s.PotionGenerationPredictionEnabled, (s, v) => s.PotionGenerationPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> AutoPlayFromDrawPilePredictionEnabled { get; } =
        Binding(s => s.AutoPlayFromDrawPilePredictionEnabled, (s, v) => s.AutoPlayFromDrawPilePredictionEnabled = v);

    public static IModSettingsValueBinding<bool> AutoHandEntryPredictionEnabled { get; } =
        Binding(s => s.AutoHandEntryPredictionEnabled, (s, v) => s.AutoHandEntryPredictionEnabled = v);

    // Resolution scope
    public static IModSettingsValueBinding<bool> InferCardOnPlayEffectsEnabled { get; } =
        Binding(s => s.InferCardOnPlayEffectsEnabled, (s, v) => s.InferCardOnPlayEffectsEnabled = v);

    public static IModSettingsValueBinding<bool> InferPotionOnUseEffectsEnabled { get; } =
        Binding(s => s.InferPotionOnUseEffectsEnabled, (s, v) => s.InferPotionOnUseEffectsEnabled = v);

    public static IModSettingsValueBinding<bool> ChainedCardEffectPredictionEnabled { get; } =
        Binding(s => s.ChainedCardEffectPredictionEnabled, (s, v) => s.ChainedCardEffectPredictionEnabled = v);

    public static IModSettingsValueBinding<bool> RandomTargetPredictionEnabled { get; } =
        Binding(s => s.RandomTargetPredictionEnabled, (s, v) => s.RandomTargetPredictionEnabled = v);

    // Damage prediction
    public static IModSettingsValueBinding<bool> CombatDamagePredictionEnabled { get; } =
        Binding(s => s.CombatDamagePredictionEnabled, (s, v) => s.CombatDamagePredictionEnabled = v);

    public static IModSettingsValueBinding<string> DamagePredictionHealthBarColor { get; } =
        Binding(s => s.DamagePredictionHealthBarColor, (s, v) => s.DamagePredictionHealthBarColor = v);

    public static IModSettingsValueBinding<string> EndTurnDamageHealthBarColor { get; } =
        Binding(s => s.EndTurnDamageHealthBarColor, (s, v) => s.EndTurnDamageHealthBarColor = v);

    public static IModSettingsValueBinding<string> EnemyTurnDamageHealthBarColor { get; } =
        Binding(s => s.EnemyTurnDamageHealthBarColor, (s, v) => s.EnemyTurnDamageHealthBarColor = v);

    // End-turn prediction presentation
    public static IModSettingsValueBinding<EndTurnPredictionDisplayMode> EndTurnDamageIndicatorDisplayMode { get; } =
        Binding(s => s.EndTurnDamageIndicatorDisplayMode, (s, v) => s.EndTurnDamageIndicatorDisplayMode = v);

    public static IModSettingsValueBinding<int> EndTurnDamageIndicatorOpacity { get; } =
        Binding(s => s.EndTurnDamageIndicatorOpacity, (s, v) => s.EndTurnDamageIndicatorOpacity = v);

    public static IModSettingsValueBinding<EndTurnPredictionDisplayMode> EndTurnHealthBarForecastDisplayMode { get; } =
        Binding(s => s.EndTurnHealthBarForecastDisplayMode, (s, v) => s.EndTurnHealthBarForecastDisplayMode = v);

    public static IModSettingsValueBinding<bool> EndTurnLethalGlowEnabled { get; } =
        Binding(s => s.EndTurnLethalGlowEnabled, (s, v) => s.EndTurnLethalGlowEnabled = v);

    public static IModSettingsValueBinding<EndTurnPredictionDisplayMode> EndTurnCardHighlightDisplayMode { get; } =
        Binding(s => s.EndTurnCardHighlightDisplayMode, (s, v) => s.EndTurnCardHighlightDisplayMode = v);

    // Debug settings
    public static IModSettingsValueBinding<bool> DebugSettingsEnabled { get; } =
        Binding(s => s.DebugSettingsEnabled, (s, v) => s.DebugSettingsEnabled = v);

    public static IModSettingsValueBinding<bool> EventDebugRerollEnabled { get; } =
        Binding(s => s.EventDebugRerollEnabled, (s, v) => s.EventDebugRerollEnabled = v);

    private static IModSettingsValueBinding<TValue> Binding<TValue>(
        Func<ModSettings, TValue> getter,
        Action<ModSettings, TValue> setter)
    {
        return ModSettingsBindings.WithDefault(
            ModSettingsBindings.Global(Entry.ModId, ModData.SettingsKey, getter, setter),
            () => getter(ModSettings.Default));
    }
}
