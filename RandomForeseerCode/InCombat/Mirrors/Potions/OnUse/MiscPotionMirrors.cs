using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Orbs;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Api;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using OutOfCombatHooks = RandomForeseer.OutOfCombat.Mirrors.HookMirrors;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

internal static class MiscPotionMirrors
{
    public static void BoneBrewOnUse(BoneBrew potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.SummonOsty(context.TargetPlayer, potion.DynamicVars.Summon.BaseValue);
    }

    public static void DistilledChaosOnUse(DistilledChaos potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.AutoPlayFromDrawPile(
            context.TargetPlayer,
            potion.DynamicVars.Repeat.IntValue,
            CardPilePosition.Top);
    }

    public static void EntropicBrewOnUse(EntropicBrew source, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer;
        var selection = new RandomPotionContext(source, target, PotionFactoryMirrors.GetOutOfCombatOptions(target));
        var rng = context.Rng.ForPlayer(target).NonCombatGeneration;
        var remaining = target.PotionSlots.Count;
        while (remaining > 0 && context.State.HasOpenPotionSlots(target))
        {
            if (!context.Simulator.TryProcureRandomPotion(selection, rng))
            {
                return;
            }

            remaining--;
        }

        if (remaining == 0)
        {
            return;
        }

        // Fork after filling open slots so hypothetical draws cannot affect later combat effects.
        var branch = context.Simulator.RunProviders?.Fork();
        foreach (var potion in PreviewEntropicBrewPotions(selection, remaining, rng.Clone(), branch))
        {
            if (!HookMirrors.ShouldProcurePotion(context.Simulator, potion, target))
            {
                return;
            }

            potion.Owner = target;
            context.History.PotionGenerated(potion);
        }
    }

    /// <summary>Previews a full belt outside combat, assuming the player frees all slots before use.</summary>
    public static IReadOnlyList<PotionModel> GenerateEntropicBrewPotions(EntropicBrew source, Player target)
    {
        List<PotionModel> potions = [];
        foreach (var potion in PreviewEntropicBrewPotions(
                     new RandomPotionContext(source, target, PotionFactoryMirrors.GetOutOfCombatOptions(target)),
                     target.PotionSlots.Count,
                     target.PlayerRng.NonCombatGeneration.Clone(),
                     PredictionApi.CreateRunProviders(target.RunState)))
        {
            if (!OutOfCombatHooks.ShouldProcurePotion(potion, target))
            {
                break;
            }

            potion.Owner = target;
            potions.Add(potion);
        }

        return potions;
    }

    private static IEnumerable<PotionModel> PreviewEntropicBrewPotions(
        RandomPotionContext selection,
        int count,
        Rng rng,
        DecisionProviders<RunDecisionProvider>? providers)
    {
        for (var i = 0; i < count; i++)
        {
            var potion = PotionFactoryMirrors.CreateRandomPotion(selection, rng, providers);
            if (potion == null)
            {
                break;
            }

            // Resuming enumeration confirms the grant. Stop enumerating if the potion is rejected.
            yield return potion;
            PotionFactoryMirrors.NotifyRandomPotionProcured(selection, potion, providers);
        }
    }

    public static void EssenceOfDarknessOnUse(EssenceOfDarkness _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer;
        var capacity = context.State.GetPlayerCombatState(target).OrbQueue.Capacity;
        context.Simulator.OrbChannel<DarkOrb>(target, capacity);
    }

    public static void FairyInABottleOnUse(FairyInABottle _, PotionOnUseMirrorContext context)
    {
        var target = context.TargetPlayer.Creature;
        var maxHp = context.State.GetCreature(target).MaxHp;
        context.Simulator.Heal(target, Math.Max(1m, maxHp * 0.3m));
    }

    public static void RadiantTinctureOnUse(RadiantTincture potion, PotionOnUseMirrorContext context)
    {
        var player = context.TargetPlayer;
        context.Simulator.GainEnergy(player, potion.DynamicVars.Energy.IntValue);
        context.Simulator.ApplyPower<RadiancePower>(
            player.Creature,
            potion.DynamicVars[nameof(RadiancePower)].BaseValue,
            potion.Owner.Creature,
            cardSource: null);
    }

    public static void StarPotionOnUse(StarPotion potion, PotionOnUseMirrorContext context)
    {
        context.Simulator.GainStars(context.TargetPlayer, potion.DynamicVars.Stars.BaseValue);
    }
}
