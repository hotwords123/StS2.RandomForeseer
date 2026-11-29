using HarmonyLib;
using RandomForeseer.Tests.Infrastructure;

namespace RandomForeseer.Tests.Compatibility;

/// <summary>
/// Verifies that the installed game accepts the Harmony assembly scan used by <see cref="Entry.Initialize"/>.
/// This catches changed runtime-only targets, injected arguments and transpiler sites without launching Godot.
/// The lemonSpire integration registers its patches separately.
/// </summary>
[Collection(GameTestCollection.Name)]
public sealed class GamePatchCompatibilityTests : GameTestBase
{
    [Fact]
    public void GameAcceptsCorePatchTargetsAndTranspilers()
    {
        var harmony = new Harmony($"RandomForeseer.Tests.Compatibility.{Guid.NewGuid():N}");
        try
        {
            harmony.PatchAll(typeof(Entry).Assembly);
            Assert.NotEmpty(harmony.GetPatchedMethods());
        }
        finally
        {
            harmony.UnpatchAll(harmony.Id);
        }
    }
}
