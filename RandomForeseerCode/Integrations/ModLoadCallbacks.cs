using MegaCrit.Sts2.Core.Modding;
using RandomForeseer.Telemetry;

namespace RandomForeseer.Integrations;

internal static class ModLoadCallbacks
{
    public static void RunWhenLoaded(string modId, Action<Mod> callback)
    {
        if (ModManager.GetLoadedMods().FirstOrDefault(mod => mod.manifest?.id == modId) is { } loadedMod)
        {
            InvokeCallback(loadedMod);
            return;
        }

        ModManager.OnModDetected += OnModDetected;
        return;

        void OnModDetected(Mod mod)
        {
            if (mod.state != ModLoadState.Loaded || mod.manifest?.id != modId)
            {
                return;
            }

            ModManager.OnModDetected -= OnModDetected;
            InvokeCallback(mod);
        }

        void InvokeCallback(Mod mod)
        {
            try
            {
                callback(mod);
            }
            catch (Exception ex)
            {
                Entry.Logger.Error($"Mod load callback failed for '{modId}': {ex.Message}");
                ModTelemetry.CaptureException(ex, "mod_load_callbacks", "invoke", new { ModId = modId });
            }
        }
    }
}
