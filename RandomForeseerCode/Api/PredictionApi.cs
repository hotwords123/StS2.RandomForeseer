using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.OutOfCombat.Patches;

namespace RandomForeseer.Api;

/// <summary>Registers decision providers and exposes prediction feature state.</summary>
/// <remarks>
/// <para>
/// Register each factory once during mod initialization. Providers are consulted in registration
/// order until one handles the decision or marks it unsupported. Notifications reach all active
/// providers of the corresponding kind in registration order, including those skipped during the decision.
/// </para>
/// <para>
/// A provider's first decision or notification calls its factory with the original game state
/// borrowed read-only. Return a fresh provider holding private prediction state, or null to opt out
/// of this prediction path. Decision inputs may include prediction copies or newly generated models.
/// </para>
/// <para>
/// When a prediction branches, active providers may be asked to fork at the branch point.
/// A factory that has already returned null stays inactive. A factory that has yet to run
/// may run once on each path, on first use.
/// </para>
/// </remarks>
public static class PredictionApi
{
    private static readonly List<Func<CombatState, CombatDecisionProvider?>> CombatFactories = [];
    private static readonly List<Func<IRunState, RunDecisionProvider?>> RunFactories = [];

    /// <summary>The public prediction API version, independent of the mod version.</summary>
    /// <remarks>
    /// During the pilot, each 0.x release may introduce breaking changes. Check for a supported
    /// version before loading an adapter. From 1.0 onward, minor updates are backward compatible.
    /// </remarks>
    public static Version ApiVersion { get; } = new(0, 1);

    /// <summary>Whether Random Foreseer has ever applied clairvoyance to this Crystal Sphere board.</summary>
    /// <remarks>
    /// Query before each interaction. Once true, the result stays true for this minigame instance
    /// even if the player disables clairvoyance. Reloading creates a new instance with its own history.
    /// </remarks>
    public static bool WasCrystalSphereClairvoyanceEnabled(CrystalSphereMinigame game) =>
        CrystalSphereClairvoyancePatch.WasEnabled(game);

    /// <summary>Registers a factory for combat predictions, including end-of-turn continuations.</summary>
    public static void RegisterCombatProvider(Func<CombatState, CombatDecisionProvider?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        CombatFactories.Add(factory);
    }

    /// <summary>Registers a factory for run decisions shared by all player views on one prediction path.</summary>
    /// <remarks>Combat predictions also use run providers for direct random potion grants.</remarks>
    public static void RegisterRunProvider(Func<IRunState, RunDecisionProvider?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        RunFactories.Add(factory);
    }

    internal static DecisionProviders<CombatDecisionProvider>? CreateCombatProviders(CombatState source) =>
        DecisionProviders<CombatDecisionProvider>.Create(CombatFactories, source);

    internal static DecisionProviders<RunDecisionProvider>? CreateRunProviders(IRunState source) =>
        DecisionProviders<RunDecisionProvider>.Create(RunFactories, source);
}
