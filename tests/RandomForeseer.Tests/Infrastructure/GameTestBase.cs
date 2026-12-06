using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Saves;
using RandomForeseer.Common;

namespace RandomForeseer.Tests.Infrastructure;

/// <summary>Owns process-global isolation for one test in <see cref="GameTestCollection"/>.</summary>
/// <remarks>
/// Derived game tests must use the GameTestCollection collection attribute. ModelDb, combat history, Logger and Harmony
/// are process-global: do not retain mutable state or patches across tests. Initialization that installs patches
/// must remain inside this base class's exception-cleanup boundary, since xUnit does not dispose a failed constructor.
/// Model state and owned patches are cleared on disposal, including failed initialization.
/// Prefer typed direct access in fixture extensions; reserve reflection for inaccessible readonly/compiler-generated
/// fields, Harmony targets and private entry points, keeping those reflection boundaries centralized.
/// </remarks>
public abstract class GameTestBase : IDisposable
{
    private static bool _assemblyInitialized;
    private static GameTestBase? _active;
    private readonly Harmony _harmony = new($"RandomForeseer.Tests.{Guid.NewGuid():N}");
    private bool _disposed;
    internal int SaveManagerReads { get; private set; }

    protected GameTestBase(bool allowInference = false, bool isolateGraphSourceServices = false)
    {
        if (_active is not null) throw new InvalidOperationException("Game tests must not run concurrently.");
        _active = this;
        try
        {
            SuppressLogger();
            // Full Player construction reads profile progress. Graph fixtures use real constructors but must
            // not initialize platform/Godot/save services; keep this optional patch in the cleanup boundary.
            if (isolateGraphSourceServices)
            {
                _harmony.Patch(AccessTools.PropertyGetter(typeof(SaveManager), nameof(SaveManager.Instance)),
                    prefix: new HarmonyMethod(typeof(GameTestBase), nameof(SkipSaveManager)));
                // ModelDb's complete catalogs require the mod loader and all game content. These fixtures have
                // an explicit basic content registry; do not initialize/cache partial global catalog providers.
                _harmony.Patch(AccessTools.PropertyGetter(typeof(ModelDb), nameof(ModelDb.AllEncounters)),
                    prefix: new HarmonyMethod(typeof(GameTestBase), nameof(EmptyEncounterCatalog)));
                _harmony.Patch(AccessTools.PropertyGetter(typeof(ModelDb), nameof(ModelDb.BadgeModels)),
                    prefix: new HarmonyMethod(typeof(GameTestBase), nameof(EmptyBadgeCatalog)));
            }
            if (!_assemblyInitialized)
            {
                AssemblyInfo.Init();
                _assemblyInitialized = true;
            }
            // Relic static initialization constructs StringName values, which needs a Godot native runtime.
            _harmony.Patch(AccessTools.Constructor(typeof(Godot.StringName), [typeof(string)]),
                prefix: new HarmonyMethod(typeof(GameTestBase), nameof(SkipStringName)));
            Patch(typeof(CompatibilityUtils), nameof(CompatibilityUtils.FilterHookListeners), nameof(Filter));
            ModelDb.ResetForTest();
            ModelDb.Init([typeof(ArtifactPower), typeof(WeakPower), typeof(VulnerablePower),
                typeof(StrengthPower), typeof(PoisonPower)]);
            CombatManager.Instance.History.Clear();
            if (allowInference)
            {
                // The headless fixture has no mod settings store.
                Patch(typeof(CompatibilityUtils), nameof(CompatibilityUtils.IsPredictionAllowedForType), nameof(Allow));
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private void SuppressLogger()
    {
        // Logger's static constructor probes Godot.OS even if log output is suppressed.
        _harmony.Patch(AccessTools.Method(typeof(Logger), "GetIsRunningFromGodotEditor"),
            prefix: new HarmonyMethod(typeof(GameTestBase), nameof(SkipGodotLoggerProbe)));
        _harmony.Patch(AccessTools.Method(typeof(Logger), nameof(Logger.WillLog)),
            prefix: new HarmonyMethod(typeof(GameTestBase), nameof(SkipLogOutput)));
    }

    private void Patch(Type type, string method, string prefix) =>
        _harmony.Patch(AccessTools.Method(type, method), prefix: new HarmonyMethod(typeof(GameTestBase), prefix));

    private static bool SkipStringName() => false;
    private static bool SkipSaveManager(ref SaveManager? __result)
    {
        _active!.SaveManagerReads++;
        __result = null;
        return false;
    }
    private static bool EmptyEncounterCatalog(ref IEnumerable<EncounterModel> __result) { __result = []; return false; }
    private static bool EmptyBadgeCatalog(ref IReadOnlyList<BadgeModel> __result) { __result = []; return false; }
    private static bool SkipGodotLoggerProbe(ref bool __result) { __result = false; return false; }
    private static bool SkipLogOutput(ref bool __result) { __result = false; return false; }
    private static bool Allow(ref bool __result) { __result = true; return false; }
    private static bool Filter(IEnumerable<AbstractModel> listeners, ref IEnumerable<AbstractModel> __result)
    {
        __result = listeners;
        return false;
    }
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            _harmony.UnpatchAll(_harmony.Id);
            CombatManager.Instance.History.Clear();
            ModelDb.ResetForTest();
        }
        finally
        {
            _active = null;
        }
        GC.SuppressFinalize(this);
    }
}
