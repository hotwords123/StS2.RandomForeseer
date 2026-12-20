using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Powers;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay;

internal static class OrbCardMirrors
{
    public static void BallLightningOnPlay(BallLightning card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.Simulator.OrbChannel<LightningOrb>(card.Owner);
    }

    public static void BulkUpOnPlay(BulkUp card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbRemoveSlots(card.Owner, card.DynamicVars[BulkUp._orbSlotVar].IntValue);
        context.ApplyPower<StrengthPower>(card.Owner.Creature);
        context.ApplyPower<DexterityPower>(card.Owner.Creature);
    }

    public static void CapacitorOnPlay(Capacitor card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbAddSlots(card.Owner, card.DynamicVars.Repeat.IntValue);
    }

    public static void ChaosOnPlay(Chaos card, CardOnPlayMirrorContext context)
    {
        for (var i = 0; i < card.DynamicVars.Repeat.IntValue; i++)
        {
            context.Simulator.OrbChannelRandom(card.Owner);
        }
    }

    public static void ChillOnPlay(Chill card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<FrostOrb>(card.Owner, context.State.HittableEnemies.Count);
    }

    public static void ColdSnapOnPlay(ColdSnap card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.Simulator.OrbChannel<FrostOrb>(card.Owner);
    }

    public static void ConsumingShadowOnPlay(ConsumingShadow card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<DarkOrb>(card.Owner, card.DynamicVars.Repeat.IntValue);
        context.ApplyPower<ConsumingShadowPower>(card.Owner.Creature);
    }

    public static void CoolheadedOnPlay(Coolheaded card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<FrostOrb>(card.Owner);
        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
    }

    public static void DarknessOnPlay(Darkness card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<DarkOrb>(card.Owner);

        var triggerCount = card.IsUpgraded ? 2 : 1;
        var darkOrbs = context.OwnerState.OrbQueue.Orbs.OfType<DarkOrb>().ToArray();
        foreach (var darkOrb in darkOrbs)
        {
            for (var i = 0; i < triggerCount; i++)
            {
                context.Simulator.OrbPassive(darkOrb);
            }
        }
    }

    public static void DualcastOnPlay(Dualcast card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbEvokeNext(card.Owner, repeat: 2);
    }

    public static void FusionOnPlay(Fusion card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<PlasmaOrb>(card.Owner);
    }

    public static void GlacierOnPlay(Glacier card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);
        context.Simulator.OrbChannel<FrostOrb>(card.Owner, 2);
    }

    public static void GlassworkOnPlay(Glasswork card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);
        context.Simulator.OrbChannel<GlassOrb>(card.Owner);
    }

    public static void HibernateOnPlay(Hibernate card, CardOnPlayMirrorContext context)
    {
        // The simulated CardPlay.Card is the mutable preview carried by context.Card.
        context.ApplyPower<HibernatePower>(card.Owner.Creature, 1m);
        context.Simulator.OrbChannel<FrostOrb>(card.Owner, card.DynamicVars.Repeat.IntValue);
    }

    public static void IceLanceOnPlay(IceLance card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.Simulator.OrbChannel<FrostOrb>(card.Owner, card.DynamicVars.Repeat.IntValue);
    }

    public static void IgnitionOnPlay(Ignition card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<PlasmaOrb>(context.TargetPlayer);
    }

    public static void MeteorStrikeOnPlay(MeteorStrike card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.Simulator.OrbChannel<PlasmaOrb>(card.Owner, 3);
    }

    public static void ModdedOnPlay(Modded card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbAddSlots(card.Owner, card.DynamicVars.Repeat.IntValue);
        context.Simulator.Draw(card.Owner, card.DynamicVars.Cards.BaseValue);
        card.EnergyCost.AddThisCombat(1);
    }

    public static void MultiCastOnPlay(MultiCast card, CardOnPlayMirrorContext context)
    {
        var repeat = context.ResolveEnergyXValue() + (card.IsUpgraded ? 1 : 0);
        context.Simulator.OrbEvokeNext(card.Owner, repeat);
    }

    public static void NullOnPlay(Null card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();
        context.ApplyPower<WeakPower>(context.Target);
        context.Simulator.OrbChannel<DarkOrb>(card.Owner);
    }

    public static void QuadcastOnPlay(Quadcast card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbEvokeNext(card.Owner, repeat: card.DynamicVars.Repeat.IntValue);
    }

    public static void RainbowOnPlay(Rainbow card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<LightningOrb>(card.Owner);
        context.Simulator.OrbChannel<FrostOrb>(card.Owner);
        context.Simulator.OrbChannel<DarkOrb>(card.Owner);
    }

    public static void RefractOnPlay(Refract card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle(card.DynamicVars.HitCount.IntValue);
        context.Simulator.OrbChannel<GlassOrb>(card.Owner, card.DynamicVars.Repeat.IntValue);
    }

    public static void ShadowShieldOnPlay(ShadowShield card, CardOnPlayMirrorContext context)
    {
        context.GainBlock(card.Owner.Creature);
        context.Simulator.OrbChannel<DarkOrb>(card.Owner);
    }

    public static void ShatterOnPlay(Shatter card, CardOnPlayMirrorContext context)
    {
        context.AttackAllOpponents();

        var orbCount = context.OwnerState.OrbQueue.Orbs.Count;
        for (var i = 0; i < orbCount; i++)
        {
            context.Simulator.OrbEvokeNext(card.Owner, repeat: 2);
        }
    }

    public static void SpinnerOnPlay(Spinner card, CardOnPlayMirrorContext context)
    {
        if (card.IsUpgraded)
        {
            context.Simulator.OrbChannel<GlassOrb>(card.Owner);
        }

        context.ApplyPower<SpinnerPower>(card.Owner.Creature);
    }

    public static void TempestOnPlay(Tempest card, CardOnPlayMirrorContext context)
    {
        var count = context.ResolveEnergyXValue() + (card.IsUpgraded ? 1 : 0);
        context.Simulator.OrbChannel<LightningOrb>(card.Owner, count);
    }

    public static void TheMagicianOnPlay(TheMagician card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbAddSlots(card.Owner, card.DynamicVars.Repeat.IntValue);

        for (var i = 0; i < card.DynamicVars.Repeat.IntValue; i++)
        {
            context.Simulator.OrbChannelRandom(card.Owner);
        }
    }

    public static void TeslaCoilOnPlay(TeslaCoil card, CardOnPlayMirrorContext context)
    {
        context.AttackSingle();

        var triggerCount = card.IsUpgraded ? 2 : 1;
        var lightningOrbs = context.OwnerState.OrbQueue.Orbs.OfType<LightningOrb>().ToArray();
        foreach (var lightningOrb in lightningOrbs)
        {
            for (var i = 0; i < triggerCount; i++)
            {
                context.Simulator.OrbPassive(lightningOrb, context.Target);
            }
        }
    }

    public static void VoltaicOnPlay(Voltaic card, CardOnPlayMirrorContext context)
    {
        var count = (int)context.Calculate(card.DynamicVars[Voltaic._calculatedChannelsKey]);
        context.Simulator.OrbChannel<LightningOrb>(card.Owner, count);
    }

    public static void ZapOnPlay(Zap card, CardOnPlayMirrorContext context)
    {
        context.Simulator.OrbChannel<LightningOrb>(card.Owner);
    }
}
