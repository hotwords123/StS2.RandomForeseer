using Godot;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.Data;
using RandomForeseer.Telemetry;

namespace RandomForeseer.OutOfCombat;

internal static class FurCoatMapPrediction
{
    private const float IconSizeRatio = 2f / 3f;

    private static readonly List<(TextureRect QuestIcon, TextureRect PreviewIcon)> ActiveIcons = [];

    public static void RefreshOpenMap()
    {
        if (NMapScreen.Instance is { } screen)
        {
            Refresh(screen);
        }
    }

    public static void Refresh(NMapScreen screen)
    {
        if (!screen.IsOpen)
        {
            return;
        }

        Clear();

        var settings = ModData.Settings;
        if (!settings.IsPredictionEnabled || !settings.AncientRelicPickupPredictionEnabled ||
            !settings.Allows(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        try
        {
            if (NEventRoom.Instance is not
                {
                    _event: AncientEventModel { IsFinished: false, Owner: { } owner },
                    Layout: NAncientEventLayout layout
                } || !LocalContext.IsMe(owner))
            {
                return;
            }

            var furCoat = layout.OptionButtons
                .Where(button => button.Option is { IsLocked: false, WasChosen: false })
                .Select(button => button.Option.Relic)
                .OfType<FurCoat>()
                .FirstOrDefault();
            if (furCoat is null)
            {
                return;
            }

            var texture = furCoat.Icon;
            var outlineTexture = furCoat.IconOutline;
            foreach (var coord in PredictMarkedCoords(furCoat))
            {
                if (screen._mapPointDictionary.TryGetValue(coord, out var point) &&
                    point is NNormalMapPoint { _questIcon: { } questIcon })
                {
                    AddIcon(questIcon, texture, outlineTexture);
                }
            }
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Could not show Fur Coat map predictions: {ex}");
            ModTelemetry.CaptureException(ex, "fur_coat_map_prediction", "refresh");
            Clear();
        }
    }

    /// <summary>Mirrors the selection of new marked rooms in <see cref="FurCoat.AfterObtained"/>.</summary>
    private static IEnumerable<MapCoord> PredictMarkedCoords(FurCoat furCoat)
    {
        var rng = new Rng(furCoat.Owner, furCoat.Id);
        var candidates = furCoat.Owner.RunState.Map.GetAllMapPoints()
            .Where(point => point.PointType is MapPointType.Monster or MapPointType.Elite &&
                            point.Quests.All(quest => quest is not FurCoat))
            .ToList();

        candidates.UnstableShuffle(rng);
        return candidates
            .Take(furCoat.DynamicVars["Combats"].IntValue)
            .Select(point => point.coord);
    }

    private static void AddIcon(TextureRect questIcon, Texture2D texture, Texture2D outlineTexture)
    {
        // Shrink around the vanilla marker's center and keep its pivot in the same place.
        var inset = questIcon.Size * ((1f - IconSizeRatio) / 2f);
        var icon = (TextureRect)questIcon.Duplicate(0);
        icon.Name = $"{Entry.ModId}_FurCoatPrediction";
        icon.UniqueNameInOwner = false;
        icon.OffsetLeft += inset.X;
        icon.OffsetTop += inset.Y;
        icon.OffsetRight -= inset.X;
        icon.OffsetBottom -= inset.Y;
        icon.PivotOffset -= inset;
        icon.Texture = texture;
        icon.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        icon.SelfModulate = new Color(0.94f, 0.94f, 0.94f, 0.94f);
        icon.MouseFilter = Control.MouseFilterEnum.Ignore;

        var outline = new TextureRect
        {
            Texture = outlineTexture,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SelfModulate = new Color(0.13f, 0.105f, 0.08f, 0.72f),
            ShowBehindParent = true,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        icon.AddChild(outline);
        outline.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        icon.Show();
        questIcon.AddSiblingSafely(icon);
        ActiveIcons.Add((questIcon, icon));
    }

    public static void SyncIconScales()
    {
        foreach (var (questIcon, previewIcon) in ActiveIcons)
        {
            if (GodotObject.IsInstanceValid(questIcon) && GodotObject.IsInstanceValid(previewIcon))
            {
                previewIcon.Scale = questIcon.Scale;
            }
        }
    }

    public static void Clear()
    {
        foreach (var (_, previewIcon) in ActiveIcons)
        {
            if (GodotObject.IsInstanceValid(previewIcon))
            {
                previewIcon.Hide();
                previewIcon.QueueFreeSafely();
            }
        }

        ActiveIcons.Clear();
    }
}
