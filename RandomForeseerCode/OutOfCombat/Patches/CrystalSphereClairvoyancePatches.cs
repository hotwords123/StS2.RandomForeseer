using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using RandomForeseer.Data;
using RandomForeseer.Settings;
using STS2RitsuLib.Settings;
using STS2RitsuLib.Utils;

namespace RandomForeseer.OutOfCombat.Patches;

[HarmonyPatch(typeof(NCrystalSphereScreen), nameof(NCrystalSphereScreen._Ready))]
internal static class CrystalSphereClairvoyancePatch
{
    private const float MaskAlpha = 0.4f;

    private static readonly AttachedState<CrystalSphereMinigame, bool> ClairvoyanceHistory = new();

    internal static bool WasEnabled(CrystalSphereMinigame game) => ClairvoyanceHistory.GetValueOrDefault(game);

    private static void Postfix(NCrystalSphereScreen __instance)
    {
        var original = __instance._mask.SelfModulate;
        Refresh(__instance, original);

        ModSettingsBindingWriteEvents.SubscribeValueWrittenWhileNodeAlive(__instance, binding =>
        {
            if (IsRefreshBinding(binding))
            {
                Refresh(__instance, original);
            }
        });
    }

    private static bool IsRefreshBinding(IModSettingsBinding binding)
    {
        return ReferenceEquals(binding, SettingsUiBindings.SingleplayerPredictionEnabled) ||
               ReferenceEquals(binding, SettingsUiBindings.MultiplayerPredictionEnabled) ||
               ReferenceEquals(binding, SettingsUiBindings.CrystalSphereClairvoyanceEnabled);
    }

    private static void Refresh(NCrystalSphereScreen screen, Color original)
    {
        if (ModData.Settings is { IsPredictionEnabled: true, CrystalSphereClairvoyanceEnabled: true })
        {
            screen._mask.SelfModulate = original with { A = MaskAlpha };
            ClairvoyanceHistory.TryAdd(screen._entity, true);
        }
        else
        {
            screen._mask.SelfModulate = original;
        }
    }
}
