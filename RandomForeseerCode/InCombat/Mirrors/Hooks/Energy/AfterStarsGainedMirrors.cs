using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Achievements;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Mirrors.Shared;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Energy;

using Registry = MethodMirrorRegistry<AbstractModel, AfterStarsGainedMirrorContext>;

/// <summary>Mirrors <see cref="AbstractModel.AfterStarsGained"/>.</summary>
internal static class AfterStarsGainedMirrors
{
    private static readonly Registry Registry = CreateRegistry();

    public static void Invoke(AbstractModel listener, AfterStarsGainedMirrorContext context)
    {
        Registry.Invoke(listener, context);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(MirrorMethodSpec.Hook(
            nameof(AbstractModel.AfterStarsGained),
            [typeof(int), typeof(Player)]));
        registry.Register<BlackHolePower>(BlackHolePowerMirrors.AfterStarsGained);
        registry.RegisterIgnored<SkillRegent2Achievement>();
        return registry;
    }
}

internal sealed class AfterStarsGainedMirrorContext : CombatMirrorContext
{
    public required Player Gainer { get; init; }

    public required int Amount { get; init; }
}
