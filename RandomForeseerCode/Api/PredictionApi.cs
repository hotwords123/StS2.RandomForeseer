using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Data;

namespace RandomForeseer.Api;

/// <summary>Registers decision providers and exposes the current state of prediction features.</summary>
/// <remarks>
/// <para>
/// Register each factory once during mod initialization. Providers are consulted in registration
/// order until one handles the decision or marks it unsupported. Notifications reach all active
/// providers in registration order, including providers skipped during the decision.
/// </para>
/// <para>
/// A provider's first decision or notification calls its factory with the original game state
/// borrowed read-only. Return a fresh provider holding private prediction state, or null to opt out
/// of the entire attempt. Each factory runs at most once per prediction attempt. A new prediction
/// or backend retry starts with fresh providers.
/// </para>
/// </remarks>
public static class PredictionApi
{
    private static readonly List<Func<CombatState, CombatDecisionProvider?>> CombatFactories = [];
    private static readonly List<Func<IRunState, RunDecisionProvider?>> RunFactories = [];

    /// <summary>Whether Crystal Sphere clairvoyance is enabled for the current run.</summary>
    /// <remarks>
    /// Includes the singleplayer or multiplayer prediction toggle. Players can change either
    /// setting while the board is open, so query this again before each interaction.
    /// </remarks>
    public static bool IsCrystalSphereClairvoyanceEnabled =>
        ModData.Settings is { IsPredictionEnabled: true, CrystalSphereClairvoyanceEnabled: true };

    /// <summary>Registers a factory for combat predictions, including end-of-turn continuations.</summary>
    public static void RegisterCombatProvider(Func<CombatState, CombatDecisionProvider?> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        CombatFactories.Add(factory);
    }

    /// <summary>Registers a factory whose provider is shared by all player views of one run prediction.</summary>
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
