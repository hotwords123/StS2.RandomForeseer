using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Models.Relics;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.TurnEnd;

using Registry = MethodMirrorRegistry<AbstractModel, ShouldTakeExtraTurnMirrorContext, bool>;

/// <summary>Mirrors <see cref="Hook.ShouldTakeExtraTurn"/>.</summary>
internal static class ShouldTakeExtraTurnMirrors
{
    private static readonly MirrorMethodSpec ShouldTakeExtraTurnEarly = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ShouldTakeExtraTurnEarly),
        [typeof(Player)]);

    private static readonly MirrorMethodSpec ShouldTakeExtraTurn = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ShouldTakeExtraTurn),
        [typeof(Player)]);

    private static readonly Registry EarlyRegistry = CreateEarlyRegistry();
    private static readonly Registry Registry = CreateRegistry();

    public static bool InvokeEarly(AbstractModel listener, ShouldTakeExtraTurnMirrorContext context)
    {
        return EarlyRegistry.TryInvokeRegistered(listener, context, out var result)
            ? result.Value
            : listener.ShouldTakeExtraTurnEarly(context.Player);
    }

    public static bool Invoke(AbstractModel listener, ShouldTakeExtraTurnMirrorContext context)
    {
        return Registry.TryInvokeRegistered(listener, context, out var result)
            ? result.Value
            : listener.ShouldTakeExtraTurn(context.Player);
    }

    private static Registry CreateEarlyRegistry()
    {
        var registry = new Registry(ShouldTakeExtraTurnEarly);
        registry.Register<PaelsEye>(PaelsEyeMirrors.ShouldTakeExtraTurnEarly);
        return registry;
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(ShouldTakeExtraTurn);
        registry.Register<ExtraTurnPower>(HandleExtraTurnPower);
        return registry;
    }

    private static bool HandleExtraTurnPower(ExtraTurnPower power, ShouldTakeExtraTurnMirrorContext context)
    {
        return power.Owner.Player == context.Player && context.State.GetPowerAmount(power) > 0;
    }
}

internal sealed class ShouldTakeExtraTurnMirrorContext : CombatMirrorContext
{
    public required Player Player { get; init; }
}
