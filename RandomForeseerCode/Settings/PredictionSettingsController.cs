using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using RandomForeseer.Data;
using RandomForeseer.InCombat.Controllers;
using RandomForeseer.InCombat.Mirrors.Cards.OnPlay;
using RandomForeseer.InCombat.Mirrors.Potions.OnUse;
using RandomForeseer.InCombat.UI;
using RandomForeseer.OutOfCombat;
using STS2RitsuLib.Settings;

namespace RandomForeseer.Settings;

internal static class PredictionSettingsController
{
    private static readonly HashSet<IModSettingsBinding> CombatRefreshBindings = new(ReferenceEqualityComparer.Instance)
    {
        SettingsUiBindings.SingleplayerPredictionEnabled,
        SettingsUiBindings.MultiplayerPredictionEnabled,
        SettingsUiBindings.FairModeEnabled,
        SettingsUiBindings.CardPlayPredictionEnabled,
        SettingsUiBindings.PotionPredictionEnabled,
        SettingsUiBindings.EndTurnPredictionEnabled,
        SettingsUiBindings.EnemyAttackPredictionEnabled,
        SettingsUiBindings.CombatCardGenerationPredictionEnabled,
        SettingsUiBindings.CardDrawPredictionEnabled,
        SettingsUiBindings.CombatCardSelectionPredictionEnabled,
        SettingsUiBindings.CombatOrbGenerationPredictionEnabled,
        SettingsUiBindings.PotionCardGenerationPredictionEnabled,
        SettingsUiBindings.PotionDrawPredictionEnabled,
        SettingsUiBindings.PotionGenerationPredictionEnabled,
        SettingsUiBindings.AutoPlayFromDrawPilePredictionEnabled,
        SettingsUiBindings.AutoHandEntryPredictionEnabled,
        SettingsUiBindings.ChainedCardEffectPredictionEnabled,
        SettingsUiBindings.RandomTargetPredictionEnabled,
        SettingsUiBindings.CombatDamagePredictionEnabled
    };

    private static bool _isRegistered;

    public static void Register()
    {
        if (_isRegistered)
        {
            return;
        }

        SyncInferenceSettings();
        ModSettingsBindingWriteEvents.ValueWritten += OnValueWritten;
        _isRegistered = true;
    }

    private static void OnValueWritten(IModSettingsBinding binding)
    {
        if (binding is not { ModId: Entry.ModId, DataKey: ModData.SettingsKey })
        {
            return;
        }

        if (ReferenceEquals(binding, SettingsUiBindings.AncientRelicPickupPredictionEnabled) ||
            ReferenceEquals(binding, SettingsUiBindings.FairModeEnabled) ||
            ReferenceEquals(binding, SettingsUiBindings.SingleplayerPredictionEnabled) ||
            ReferenceEquals(binding, SettingsUiBindings.MultiplayerPredictionEnabled))
        {
            RunSafely(FurCoatMapPrediction.RefreshOpenMap);
        }

        if (ReferenceEquals(binding, SettingsUiBindings.InferCardOnPlayEffectsEnabled) ||
            ReferenceEquals(binding, SettingsUiBindings.InferPotionOnUseEffectsEnabled))
        {
            RunSafely(SyncInferenceSettings);
        }
        else if (ReferenceEquals(binding, SettingsUiBindings.PredictBaseGameCardsOnly))
        {
            RunSafely(CardOnPlayMirrors.InvalidateLookupCache);
        }

        if (NCombatRoom.Instance != null && CombatManager.Instance.IsInProgress)
        {
            RefreshCombatPrediction(binding);
        }
    }

    private static void RefreshCombatPrediction(IModSettingsBinding binding)
    {
        if (ReferenceEquals(binding, SettingsUiBindings.DamagePredictionHealthBarColor) ||
            ReferenceEquals(binding, SettingsUiBindings.EndTurnDamageHealthBarColor) ||
            ReferenceEquals(binding, SettingsUiBindings.EnemyTurnDamageHealthBarColor))
        {
            DamagePredictionHealthBarForecast.RefreshActiveForecasts();
        }
        else if (ReferenceEquals(binding, SettingsUiBindings.EndTurnHealthBarForecastDisplayMode))
        {
            RunSafely(CombatPredictionDisplay.RefreshForEndTurnHealthBarChange);
        }
        else if (ReferenceEquals(binding, SettingsUiBindings.EndTurnDamageIndicatorDisplayMode) ||
                 ReferenceEquals(binding, SettingsUiBindings.EndTurnDamageIndicatorOpacity) ||
                 ReferenceEquals(binding, SettingsUiBindings.EndTurnLethalGlowEnabled) ||
                 ReferenceEquals(binding, SettingsUiBindings.EndTurnCardHighlightDisplayMode) ||
                 ReferenceEquals(binding, SettingsUiBindings.CardHighlightSourceIconsEnabled))
        {
            CombatPredictionDisplay.RefreshEndTurnDisplay();
        }
        else if (CombatRefreshBindings.Contains(binding))
        {
            CombatPredictionRefreshController.RefreshForSettingsChange();
        }
    }

    private static void SyncInferenceSettings()
    {
        var settings = ModData.Settings;
        CardOnPlayMirrors.AllowInference = settings.InferCardOnPlayEffectsEnabled;
        PotionOnUseMirrors.AllowInference = settings.InferPotionOnUseEffectsEnabled;
    }

    private static void RunSafely(Action applyChange)
    {
        try
        {
            applyChange();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Could not apply prediction setting change: {ex}");
        }
    }
}
