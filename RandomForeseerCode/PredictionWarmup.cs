using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Odds;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.HoverTips;
using RandomForeseer.ObjectGraph;
using RandomForeseer.Runtime;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer;

/// <summary>Warms first-hover code on the main thread before the intro, without starting a prediction.</summary>
internal static class PredictionWarmup
{
    public static void Run()
    {
        // Resolve version-sensitive types inside each callback so JIT failures stay local to that step.
        TryWarm(nameof(AfterObtainedMirrors), static () => WarmRegistry(typeof(AfterObtainedMirrors)));
        TryWarm(nameof(CardRewardHookMirrors), static () => WarmRegistry(typeof(CardRewardHookMirrors)));
        TryWarm(nameof(WarmObjectGraph), WarmObjectGraph);
        TryWarm(nameof(WarmLayout), WarmLayout);
    }

    private static void TryWarm(string name, Action warmup)
    {
        try
        {
            warmup();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"Prediction warmup failed for {name}: {ex}");
        }
    }

    private static void WarmRegistry(Type type)
    {
        // Detect missing model types while compiling the initializer, before starting static initialization.
        RuntimeHelpers.PrepareMethod(type.TypeInitializer!.MethodHandle);
        RuntimeHelpers.RunClassConstructor(type.TypeHandle);
    }

    private static void WarmObjectGraph()
    {
        using var scope = new PredictionObjectScope();
        var copier = new PredictionGraphCopier(scope, RuntimeGraphPolicy.Instance);

        // Each enum key type needs its own dictionary copier. Use standalone data for those and shared collections.
        copier.Copy(new
        {
            Rngs = new RunRngSet(new Rng(0)),
            PlayerRngs = new PlayerRngSet(0),
            Odds = new RunOddsSet(new Rng(0)),
            Bag = new RelicGrabBag(),
            Items = new List<object> { new object() },
            Index = new Dictionary<string, object> { ["key"] = new object() },
            Tags = new HashSet<string> { "key" }
        });
    }

    private static void WarmLayout()
    {
        var cards = CardLayout.GetCandidates([new(320, 470), new(420, 570), new(320, 470)]).ToArray();
        var text = TextLayout.GetCandidates([new(360, 140), new(360, 120), new(360, 160)], new(12, 10), 1000);
        var source = new HoverTipSource(new(440, 740, 1040, 125), HoverTipAlignment.None, 12);
        var solver = new PredictionHoverTipLayoutSolver(new(0, 0, 1920, 1080), source, cards);
        solver.Solve(text);
    }
}
