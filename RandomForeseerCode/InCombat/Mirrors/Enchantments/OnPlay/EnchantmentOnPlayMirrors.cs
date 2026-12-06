using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Enchantments;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.ValueProps;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.InCombat.Simulation;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Enchantments.OnPlay;

using Registry = MethodMirrorRegistry<EnchantmentModel, EnchantmentOnPlayMirrorContext>;

// Simulation-facing facade and central registration index for mirrored EnchantmentModel.OnPlay behavior.
internal static class EnchantmentOnPlayMirrors
{
    private static readonly MirrorMethodSpec OnPlay = new(
        typeof(EnchantmentModel),
        nameof(EnchantmentModel.OnPlay),
        ReflectionFlags.PublicInstance,
        [typeof(PlayerChoiceContext), typeof(CardPlay)]);

    private static readonly Registry Registry = CreateRegistry();

    public static MirrorDispatchResult Invoke(
        CombatPredictionSimulator simulator,
        PredictedCard card,
        CardPlay cardPlay,
        EnchantmentModel enchantment)
    {
        return Registry.Invoke(enchantment, new EnchantmentOnPlayMirrorContext
        {
            Simulator = simulator,
            Card = card,
            CardPlay = cardPlay
        });
    }

    private static Registry CreateRegistry()
    {
        var registry = new Registry(OnPlay);

        registry.Register<Adroit>(HandleAdroit);
        registry.Register<Corrupted>(HandleCorrupted);
        registry.Register<Inky>(HandleInky);
        registry.Register<Momentum>(HandleMomentum);
        registry.Register<Sown>(HandleSown);
        registry.Register<Swift>(HandleSwift);

        return registry;
    }

    private static void HandleAdroit(Adroit enchantment, EnchantmentOnPlayMirrorContext context)
    {
        context.Simulator.GainBlock(
            context.PreviewCard.Owner.Creature,
            enchantment.DynamicVars.Block,
            context.Card,
            context.CardPlay);
    }

    private static void HandleCorrupted(Corrupted enchantment, EnchantmentOnPlayMirrorContext context)
    {
        var owner = context.PreviewCard.Owner.Creature;
        context.Simulator.Damage(
            [owner],
            2m,
            DamageProps.cardHpLoss,
            owner,
            context.Card,
            context.CardPlay);
    }

    private static void HandleInky(Inky enchantment, EnchantmentOnPlayMirrorContext context)
    {
        var targets = context.PreviewCard.TargetType switch
        {
            TargetType.AllEnemies => context.State.HittableEnemies,
            _ when context.CardPlay.Target is { } target => [target],
            _ => []
        };

        context.Simulator.ApplyPower<WeakPower>(
            targets,
            enchantment.DynamicVars.Weak.BaseValue,
            context.PreviewCard.Owner.Creature,
            context.Card);
    }

    private static void HandleMomentum(Momentum enchantment, EnchantmentOnPlayMirrorContext context)
    {
        enchantment._extraDamage += enchantment.Amount;
    }

    private static void HandleSown(Sown enchantment, EnchantmentOnPlayMirrorContext context)
    {
        if (enchantment.Status != EnchantmentStatus.Normal)
        {
            return;
        }

        context.Simulator.GainEnergy(context.PreviewCard.Owner, enchantment.Amount);
    }

    private static void HandleSwift(Swift enchantment, EnchantmentOnPlayMirrorContext context)
    {
        if (enchantment.Status != EnchantmentStatus.Normal)
        {
            return;
        }

        context.Simulator.Draw(context.PreviewCard.Owner, enchantment.Amount);
    }
}
