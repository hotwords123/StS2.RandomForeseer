using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using RandomForeseer.Common.Mirrors;

namespace RandomForeseer.InCombat.Mirrors.Hooks.Orb;

using Registry = MethodMirrorRegistry<AbstractModel, ModifyOrbValueMirrorContext, decimal>;

internal static class ModifyOrbValueMirrors
{
    private static readonly MirrorMethodSpec Method = MirrorMethodSpec.Hook(
        nameof(AbstractModel.ModifyOrbValue),
        [typeof(OrbModel), typeof(decimal)]);

    private static readonly Registry Registry = CreateRegistry();

    public static decimal Invoke(AbstractModel listener, ModifyOrbValueMirrorContext context)
    {
        return Registry.TryInvokeRegistered(listener, context, out var result)
            ? result.Value
            : listener.ModifyOrbValue(context.Orb, context.Value);
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(Method);
        registry.Register<FocusPower>(HandleFocusPower);
        return registry;
    }

    private static decimal HandleFocusPower(FocusPower power, ModifyOrbValueMirrorContext context)
    {
        return power.Owner.Player == context.Orb.Owner
            ? Math.Max(context.Value + context.State.GetPowerAmount(power), 0m)
            : context.Value;
    }
}

internal sealed class ModifyOrbValueMirrorContext : CombatMirrorContext
{
    public required OrbModel Orb { get; init; }

    public required decimal Value { get; set; }
}
