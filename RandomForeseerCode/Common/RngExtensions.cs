
using MegaCrit.Sts2.Core.Random;

namespace RandomForeseer.Common;

internal static class RngExtensions
{
    public static Rng Clone(this Rng rng)
    {
        // StS2 v0.109.0 serializes the complete Xoshiro state instead of rebuilding it from a
        // seed and counter. Round-tripping that state keeps prediction cloning constant-time.
        return new Rng(rng.ToSerializable());
    }

    public static void Advance(this Rng rng, int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);

        // StS2 v0.108.0 FastForwardCounter advanced MegaRandom once per discarded value.
        // v0.109.0 removed counter-based reconstruction, so discard raw draws directly.
        for (var i = 0; i < count; i++)
        {
            _ = rng.NextUnsignedLong();
        }
    }
}
