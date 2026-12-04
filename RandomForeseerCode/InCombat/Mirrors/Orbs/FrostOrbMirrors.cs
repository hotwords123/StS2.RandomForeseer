using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;

namespace RandomForeseer.InCombat.Mirrors.Orbs;

internal static class FrostOrbMirrors
{
    // Mirrors FrostOrb.BeforeTurnEndOrbTrigger by forwarding through OrbModel.TriggerPassive.
    public static void BeforeTurnEndOrbTrigger(FrostOrb orb, OrbMirrorContext context)
    {
        context.Simulator.TriggerOrbPassive(orb, target: null);
    }

    // Mirrors FrostOrb.Passive without VFX/SFX or waits.
    public static void Passive(FrostOrb orb, OrbPassiveMirrorContext context)
    {
        Block(orb, context, 2m);
    }

    // Mirrors FrostOrb.Evoke without VFX/SFX or waits.
    public static IReadOnlyList<Creature> Evoke(FrostOrb orb, OrbMirrorContext context)
    {
        return Block(orb, context, 5m);
    }

    private static IReadOnlyList<Creature> Block(FrostOrb orb, OrbMirrorContext context, decimal baseValue)
    {
        context.Simulator.GainBlock(orb.Owner.Creature, GetValue(), ValueProp.Unpowered);

        if (!context.State.HasPower<HibernatePower>(orb.Owner.Creature))
        {
            return [orb.Owner.Creature];
        }

        // StS2 v0.108.0 grants the owner block first, then the same block to all other players.
        var allPlayers = context.State.CombatState.Players;
        foreach (var player in allPlayers)
        {
            if (player != orb.Owner)
            {
                context.Simulator.GainBlock(player.Creature, GetValue(), ValueProp.Unpowered);
            }
        }

        return [.. allPlayers.Select(player => player.Creature)];

        decimal GetValue() => HookMirrors.ModifyOrbValue(context.Simulator, orb, baseValue);
    }
}
