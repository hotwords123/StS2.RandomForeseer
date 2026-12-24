using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Events;
using RandomForeseer.Data;
using RandomForeseer.Localization;
using RandomForeseer.OutOfCombat;
using STS2RitsuLib;
using STS2RitsuLib.Settings;

namespace RandomForeseer.Settings;

internal static class SettingsBootstrap
{
    public static void Register()
    {
        RegisterMainPage();
        RegisterOutOfCombatSettingsPage();
        RitsuLibFramework.SubscribeLifecycleOnce<ModelIdsInitializedEvent>(_ => RegisterEventPredictionSettingsPage());
        RegisterInCombatSettingsPage();
        RegisterDebugPage();
    }

    private static void RegisterMainPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .WithModDisplayName(T("mod.name"))
            .WithTitle(T("page.title"))
            .WithDescription(T("page.description"))
            .WithSortOrder(0)
            .AddSection("general_prediction", section => section
                .WithTitle(T("section.general_prediction.title"))
                .WithDescription(T("section.general_prediction.description"))
                .AddToggle("singleplayer_prediction_enabled", SettingsUiBindings.SingleplayerPredictionEnabled)
                .AddToggle("multiplayer_prediction_enabled", SettingsUiBindings.MultiplayerPredictionEnabled)
                .AddToggle("fair_mode_enabled", SettingsUiBindings.FairModeEnabled))
            .AddSection("prediction_page_navigation", section => section
                .WithTitle(T("section.prediction_page_navigation.title"))
                .WithDescription(T("section.prediction_page_navigation.description"))
                .AddSubPage("out_of_combat_prediction")
                .AddSubPage("in_combat_prediction"))
            .AddSection("hover_tip_presentation", section => section
                .WithTitle(T("section.hover_tip_presentation.title"))
                .WithDescription(T("section.hover_tip_presentation.description"))
                .AddEnumChoice("prediction_drift_warning_level", SettingsUiBindings.PredictionDriftWarningLevel)
                .AddEnumChoice("prediction_text_hover_tip_order", SettingsUiBindings.PredictionTextHoverTipOrder)
                .AddEnumChoice("prediction_card_hover_tip_order", SettingsUiBindings.PredictionCardHoverTipOrder)
                .AddToggle("prediction_card_hover_tip_source_icons_enabled", SettingsUiBindings.PredictionCardHoverTipSourceIconsEnabled)
                .AddKeyBinding(
                    "prediction_hover_tip_page_key",
                    T("key.prediction_hover_tip_page_key.label"),
                    SettingsUiBindings.PredictionHoverTipPageKey,
                    description: T("key.prediction_hover_tip_page_key.description")))
            .AddSection("compatibility", section => section
                .WithTitle(T("section.compatibility.title"))
                .WithDescription(T("section.compatibility.description"))
                .AddToggle("predict_base_game_cards_only", SettingsUiBindings.PredictBaseGameCardsOnly)
                .AddToggle("invoke_base_game_hook_listeners_only", SettingsUiBindings.InvokeBaseGameHookListenersOnly)));
    }

    private static void RegisterOutOfCombatSettingsPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .AsChildOf(Entry.ModId)
            .WithTitle(T("page.out_of_combat_prediction.title"))
            .WithDescription(T("page.out_of_combat_prediction.description"))
            .WithSortOrder(0)
            .AddSection("out_of_combat_prediction_sources", section => section
                .WithTitle(T("section.out_of_combat_prediction_sources.title"))
                .WithDescription(T("section.out_of_combat_prediction_sources.description"))
                .AddHeader("general_out_of_combat_predictions")
                .AddToggle("deck_transform_prediction_enabled", SettingsUiBindings.DeckTransformPredictionEnabled)
                .AddToggle("next_act_prediction_enabled", SettingsUiBindings.NextActPredictionEnabled)
                .AddToggle("blitz_merchant_prediction_enabled", SettingsUiBindings.BlitzMerchantPredictionEnabled)
                .AddHeader("event_predictions")
                .AddToggle("event_option_prediction_enabled", SettingsUiBindings.EventOptionPredictionEnabled)
                .AddSubPage("event_option_predictions")
                .WithEntryEnabledWhen("open_event_option_predictions_page", SettingsUiBindings.EventOptionPredictionEnabled.Read)
                .AddIntSlider(
                    "slippery_bridge_reroll_preview_count",
                    SettingsUiBindings.SlipperyBridgeRerollPreviewCount,
                    minValue: 1,
                    maxValue: 10)
                .WithEntryEnabledWhen(
                    "slippery_bridge_reroll_preview_count",
                    () => ModData.Settings.AllowsEventOptionPrediction(ModelDb.GetId<SlipperyBridge>().Entry))
                .AddToggle("crystal_sphere_clairvoyance_enabled", SettingsUiBindings.CrystalSphereClairvoyanceEnabled)
                .AddHeader("relic_predictions")
                .AddToggle("relic_pickup_prediction_enabled", SettingsUiBindings.RelicPickupPredictionEnabled)
                .AddToggle("ancient_relic_pickup_prediction_enabled", SettingsUiBindings.AncientRelicPickupPredictionEnabled)
                .AddToggle("merchant_restock_prediction_enabled", SettingsUiBindings.MerchantRestockPredictionEnabled)
                .AddToggle("driftwood_reroll_prediction_enabled", SettingsUiBindings.DriftwoodRerollPredictionEnabled)
                .AddIntSlider(
                    "driftwood_reroll_preview_count",
                    SettingsUiBindings.DriftwoodRerollPreviewCount,
                    minValue: 1,
                    maxValue: 5)
                .WithEntryEnabledWhen(
                    "driftwood_reroll_preview_count",
                    () => SettingsUiBindings.DriftwoodRerollPredictionEnabled.Read())
                .AddToggle("paels_wing_sacrifice_prediction_enabled", SettingsUiBindings.PaelsWingSacrificePredictionEnabled)
                .AddToggle("rest_site_prediction_enabled", SettingsUiBindings.RestSitePredictionEnabled)),
            "out_of_combat_prediction");
    }

    private static void RegisterEventPredictionSettingsPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page =>
        {
            page.AsChildOf("out_of_combat_prediction")
                .WithTitle(T("page.event_option_predictions.title"))
                .WithDescription(T("page.event_option_predictions.description"))
                .WithEnabledWhen(SettingsUiBindings.EventOptionPredictionEnabled.Read);

            foreach (var group in EventOptionPrediction.GroupSupportedEventsByAct())
            {
                var actId = group.Key?.Id.Entry;
                var sectionId = actId is null ? "multiple_acts" : $"act_{actId}";
                var title = actId is null
                    ? T("section.multiple_acts.title")
                    : ModSettingsText.LocString("acts", $"{actId}.title", actId);

                page.AddSection(sectionId, section =>
                {
                    section.WithTitle(title);
                    foreach (var eventModel in group)
                    {
                        var eventId = eventModel.Id.Entry;
                        section.AddToggle(
                            eventId,
                            ModSettingsText.LocString("events", $"{eventId}.title", eventId),
                            SettingsUiBindings.ForEventOptionPrediction(eventId));
                    }
                });
            }
        }, "event_option_predictions");
    }

    private static void RegisterInCombatSettingsPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .AsChildOf(Entry.ModId)
            .WithTitle(T("page.in_combat_prediction.title"))
            .WithDescription(T("page.in_combat_prediction.description"))
            .WithSortOrder(1)
            .AddSection("in_combat_prediction_sources", section => section
                .WithTitle(T("section.in_combat_prediction_sources.title"))
                .WithDescription(T("section.in_combat_prediction_sources.description"))
                .AddHeader("card_and_potion_predictions")
                .AddToggle("card_play_prediction_enabled", SettingsUiBindings.CardPlayPredictionEnabled)
                .AddToggle("predict_all_combat_cards", SettingsUiBindings.PredictAllCombatCards)
                .WithEntryEnabledWhen(
                    "predict_all_combat_cards",
                    () => SettingsUiBindings.CardPlayPredictionEnabled.Read())
                .AddToggle("potion_prediction_enabled", SettingsUiBindings.PotionPredictionEnabled)
                .AddToggle("combat_transform_prediction_enabled", SettingsUiBindings.CombatTransformPredictionEnabled)
                .AddHeader("end_turn_predictions")
                .AddToggle("end_turn_prediction_enabled", SettingsUiBindings.EndTurnPredictionEnabled)
                .AddToggle("enemy_attack_prediction_enabled", SettingsUiBindings.EnemyAttackPredictionEnabled)
                .WithEntryEnabledWhen(
                    "enemy_attack_prediction_enabled",
                    () =>
                        SettingsUiBindings.EndTurnPredictionEnabled.Read() &&
                        SettingsUiBindings.CombatDamagePredictionEnabled.Read())
                .AddHeader("frozen_eye_predictions")
                .AddToggle("frozen_eye_enabled", SettingsUiBindings.FrozenEyeEnabled)
                .AddToggle("shuffle_prediction_enabled", SettingsUiBindings.ShufflePredictionEnabled)
                .WithEntryEnabledWhen(
                    "shuffle_prediction_enabled",
                    () => SettingsUiBindings.FrozenEyeEnabled.Read()))
            .AddSection("card_effect_prediction", section => section
                .WithTitle(T("section.card_effect_prediction.title"))
                .WithDescription(T("section.card_effect_prediction.description"))
                .WithEnabledWhen(() =>
                    SettingsUiBindings.CardPlayPredictionEnabled.Read() ||
                    SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .AddToggle("combat_card_generation_prediction_enabled", SettingsUiBindings.CombatCardGenerationPredictionEnabled)
                .AddToggle("card_draw_prediction_enabled", SettingsUiBindings.CardDrawPredictionEnabled)
                .AddToggle("combat_card_selection_prediction_enabled", SettingsUiBindings.CombatCardSelectionPredictionEnabled)
                .AddToggle("card_highlight_source_icons_enabled", SettingsUiBindings.CardHighlightSourceIconsEnabled)
                .AddToggle("combat_orb_generation_prediction_enabled", SettingsUiBindings.CombatOrbGenerationPredictionEnabled))
            .AddSection("potion_effect_prediction", section => section
                .WithTitle(T("section.potion_effect_prediction.title"))
                .WithDescription(T("section.potion_effect_prediction.description"))
                .WithEnabledWhen(() => SettingsUiBindings.PotionPredictionEnabled.Read())
                .AddToggle("potion_card_generation_prediction_enabled", SettingsUiBindings.PotionCardGenerationPredictionEnabled)
                .AddToggle("potion_draw_prediction_enabled", SettingsUiBindings.PotionDrawPredictionEnabled))
            .AddSection("shared_prediction", section => section
                .WithTitle(T("section.shared_prediction.title"))
                .WithDescription(T("section.shared_prediction.description"))
                .WithEnabledWhen(() =>
                    SettingsUiBindings.CardPlayPredictionEnabled.Read() ||
                    SettingsUiBindings.PotionPredictionEnabled.Read() ||
                    SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .AddToggle("potion_generation_prediction_enabled", SettingsUiBindings.PotionGenerationPredictionEnabled)
                .AddToggle("auto_play_from_draw_pile_prediction_enabled", SettingsUiBindings.AutoPlayFromDrawPilePredictionEnabled)
                .AddToggle("auto_hand_entry_prediction_enabled", SettingsUiBindings.AutoHandEntryPredictionEnabled))
            .AddSection("resolution_scope", section => section
                .WithTitle(T("section.resolution_scope.title"))
                .WithDescription(T("section.resolution_scope.description"))
                .WithEnabledWhen(() =>
                    SettingsUiBindings.CardPlayPredictionEnabled.Read() ||
                    SettingsUiBindings.PotionPredictionEnabled.Read() ||
                    SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .AddToggle("infer_card_on_play_effects_enabled", SettingsUiBindings.InferCardOnPlayEffectsEnabled)
                .AddToggle("infer_potion_on_use_effects_enabled", SettingsUiBindings.InferPotionOnUseEffectsEnabled)
                .WithEntryEnabledWhen(
                    "infer_potion_on_use_effects_enabled",
                    () => SettingsUiBindings.PotionPredictionEnabled.Read())
                .AddToggle("chained_card_effect_prediction_enabled", SettingsUiBindings.ChainedCardEffectPredictionEnabled)
                .WithEntryEnabledWhen(
                    "chained_card_effect_prediction_enabled",
                    () =>
                        SettingsUiBindings.CardPlayPredictionEnabled.Read() ||
                        SettingsUiBindings.PotionPredictionEnabled.Read())
                .AddToggle("random_target_prediction_enabled", SettingsUiBindings.RandomTargetPredictionEnabled))
            .AddSection("damage_prediction", section => section
                .WithTitle(T("section.damage_prediction.title"))
                .WithDescription(T("section.damage_prediction.description"))
                .WithEnabledWhen(() =>
                    SettingsUiBindings.CardPlayPredictionEnabled.Read() ||
                    SettingsUiBindings.PotionPredictionEnabled.Read() ||
                    SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .AddToggle("combat_damage_prediction_enabled", SettingsUiBindings.CombatDamagePredictionEnabled)
                .AddColor("damage_prediction_health_bar_color", SettingsUiBindings.DamagePredictionHealthBarColor)
                .AddColor("end_turn_damage_health_bar_color", SettingsUiBindings.EndTurnDamageHealthBarColor)
                .AddColor("enemy_turn_damage_health_bar_color", SettingsUiBindings.EnemyTurnDamageHealthBarColor)
                .WithEntryEnabledWhen(
                    "damage_prediction_health_bar_color",
                    () => SettingsUiBindings.CombatDamagePredictionEnabled.Read())
                .WithEntryEnabledWhen(
                    "end_turn_damage_health_bar_color",
                    () => SettingsUiBindings.CombatDamagePredictionEnabled.Read() &&
                          SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .WithEntryEnabledWhen(
                    "enemy_turn_damage_health_bar_color",
                    () =>
                        SettingsUiBindings.CombatDamagePredictionEnabled.Read() &&
                        SettingsUiBindings.EndTurnPredictionEnabled.Read() &&
                        SettingsUiBindings.EnemyAttackPredictionEnabled.Read()))
            .AddSection("end_turn_prediction", section => section
                .WithTitle(T("section.end_turn_prediction.title"))
                .WithEnabledWhen(() => SettingsUiBindings.EndTurnPredictionEnabled.Read())
                .AddEnumChoice(
                    "end_turn_damage_indicator_display_mode",
                    SettingsUiBindings.EndTurnDamageIndicatorDisplayMode,
                    optionKey: "end_turn_prediction_display_mode")
                .AddIntSlider(
                    "end_turn_damage_indicator_opacity",
                    SettingsUiBindings.EndTurnDamageIndicatorOpacity,
                    minValue: 10,
                    maxValue: 100,
                    step: 5,
                    valueFormatter: static value => $"{value}%")
                .AddEnumChoice(
                    "end_turn_health_bar_forecast_display_mode",
                    SettingsUiBindings.EndTurnHealthBarForecastDisplayMode,
                    optionKey: "end_turn_prediction_display_mode")
                .AddToggle("end_turn_lethal_glow_enabled", SettingsUiBindings.EndTurnLethalGlowEnabled)
                .AddEnumChoice(
                    "end_turn_card_highlight_display_mode",
                    SettingsUiBindings.EndTurnCardHighlightDisplayMode,
                    optionKey: "end_turn_prediction_display_mode")
                .WithEntryEnabledWhen(
                    "end_turn_damage_indicator_display_mode",
                    () => SettingsUiBindings.CombatDamagePredictionEnabled.Read())
                .WithEntryEnabledWhen(
                    "end_turn_damage_indicator_opacity",
                    () =>
                        SettingsUiBindings.CombatDamagePredictionEnabled.Read() &&
                        SettingsUiBindings.EndTurnDamageIndicatorDisplayMode.Read() != EndTurnPredictionDisplayMode.Off)
                .WithEntryEnabledWhen(
                    "end_turn_health_bar_forecast_display_mode",
                    () => SettingsUiBindings.CombatDamagePredictionEnabled.Read())
                .WithEntryEnabledWhen(
                    "end_turn_lethal_glow_enabled",
                    () => SettingsUiBindings.CombatDamagePredictionEnabled.Read())
                .WithEntryEnabledWhen(
                    "end_turn_card_highlight_display_mode",
                    () => SettingsUiBindings.CombatCardSelectionPredictionEnabled.Read()))
            .AddSection("experimental_features", section => section
                .WithTitle(T("section.experimental_features.title"))
                .WithDescription(T("section.experimental_features.description"))
                .Collapsible(startCollapsed: true)
                // RitsuLib rejects empty sections; keep a placeholder until another experimental setting is added.
                .AddParagraph("no_experimental_features")),
            "in_combat_prediction");
    }

    private static void RegisterDebugPage()
    {
        RitsuLibFramework.RegisterModSettings(Entry.ModId, page => page
            .WithTitle(T("page.debug.title"))
            .WithDescription(T("page.debug.description"))
            .WithSortOrder(1)
            .WithVisibleWhen(() => SettingsUiBindings.DebugSettingsEnabled.Read())
            .AddSection("event_debug", section => section
                .WithTitle(T("section.event_debug.title"))
                .WithDescription(T("section.event_debug.description"))
                .AddToggle("event_debug_reroll_enabled", SettingsUiBindings.EventDebugRerollEnabled))
            .AddSection("relic_pickup_debug", section => section
                .WithTitle(T("section.relic_pickup_debug.title"))
                .WithDescription(T("section.relic_pickup_debug.description"))
                .AddButton(
                    "offer_predicted_non_ancient_relics",
                    Debug.RelicPickupDebugRewards.OfferPredictedNonAncientRelics,
                    ModSettingsButtonTone.Danger)
                .AddButton(
                    "open_predicted_treasure_room",
                    Debug.RelicPickupDebugRewards.OpenPredictedTreasureRoom,
                    ModSettingsButtonTone.Danger)
                .AddButton(
                    "open_relic_trader_pickup_test",
                    Debug.RelicPickupDebugRewards.OpenRelicTraderPickupTest,
                    ModSettingsButtonTone.Danger))
            .AddSection("telemetry_debug", section => section
                .WithTitle(T("section.telemetry_debug.title"))
                .WithDescription(T("section.telemetry_debug.description"))
                .AddButton(
                    "capture_manual_telemetry_exception",
                    Debug.TelemetryDebugActions.CaptureManualException,
                    ModSettingsButtonTone.Danger)
                .AddButton(
                    "capture_automatic_telemetry_exception",
                    Debug.TelemetryDebugActions.CaptureAutomaticException,
                    ModSettingsButtonTone.Danger)),
            "debug");
    }

    private static ModSettingsText T(string key)
    {
        return ModSettingsText.I18N(ModLocalization.SettingsLocalization, key, key);
    }

    extension(ModSettingsSectionBuilder section)
    {
        private ModSettingsSectionBuilder AddToggle(string id, IModSettingsValueBinding<bool> binding)
        {
            return section.AddToggle(id, T($"toggle.{id}.label"), binding, T($"toggle.{id}.description"));
        }

        private ModSettingsSectionBuilder AddColor(
            string id,
            IModSettingsValueBinding<string> binding,
            bool editAlpha = true,
            bool editIntensity = false)
        {
            return section.AddColor(
                id,
                T($"color.{id}.label"),
                binding,
                T($"color.{id}.description"),
                editAlpha,
                editIntensity);
        }

        private ModSettingsSectionBuilder AddIntSlider(
            string id,
            IModSettingsValueBinding<int> binding,
            int minValue,
            int maxValue,
            int step = 1,
            Func<int, string>? valueFormatter = null)
        {
            return section.AddIntSlider(
                id,
                T($"slider.{id}.label"),
                binding,
                minValue: minValue,
                maxValue: maxValue,
                step: step,
                valueFormatter: valueFormatter,
                description: T($"slider.{id}.description"));
        }

        private ModSettingsSectionBuilder AddSubPage(string pageId)
        {
            return section.AddSubpage(
                $"open_{pageId}_page",
                T($"page.{pageId}.title"),
                pageId,
                T("button.open_page.text"),
                T($"page.{pageId}.description"));
        }

        private ModSettingsSectionBuilder AddHeader(string id)
        {
            return section.AddHeader(id, T($"header.{id}.label"));
        }

        private ModSettingsSectionBuilder AddEnumChoice<TValue>(
            string id,
            IModSettingsValueBinding<TValue> binding,
            string? optionKey = null,
            ModSettingsChoicePresentation presentation = ModSettingsChoicePresentation.Dropdown)
            where TValue : struct, Enum
        {
            return section.AddEnumChoice(
                id,
                T($"choice.{id}.label"),
                binding,
                value => T($"choice.{optionKey ?? id}.option.{value}"),
                T($"choice.{id}.description"),
                presentation);
        }

        private ModSettingsSectionBuilder AddButton(
            string id,
            Action action,
            ModSettingsButtonTone tone = ModSettingsButtonTone.Normal)
        {
            return section.AddButton(
                id,
                T($"button.{id}.label"),
                T($"button.{id}.text"),
                action,
                tone,
                T($"button.{id}.description"));
        }

        private ModSettingsSectionBuilder AddParagraph(string id)
        {
            return section.AddParagraph(id, T($"paragraph.{id}.text"));
        }
    }
}
