using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Runtime.Mirrors;

namespace RandomForeseer.Runtime.Run.Mirrors;

/// <summary>Mirrors <see cref="RelicModel.AfterObtained"/> for supported pickup effects.</summary>
internal static class AfterObtainedMirrors
{
    private delegate void Handler(RelicModel relic, RunContext context);

    private static readonly MethodMirrorRegistry<Handler> Registry = MirrorRegistry.Define<Handler>(
        typeof(RelicModel).GetMethod(nameof(RelicModel.AfterObtained))!,
        static (_, _) => { });

    static AfterObtainedMirrors()
    {
        Registry.Register<GlassEye>(HandleGlassEye);
        Registry.Register<HeftyTablet>(HandleHeftyTablet);
        Registry.Register<LeadPaperweight>(HandleLeadPaperweight);
        Registry.Register<MassiveScroll>(HandleMassiveScroll);
        Registry.Register<Orrery>(HandleOrrery);
    }

    public static bool IsRegistered(RelicModel relic) =>
        Registry.TryGetRegisteredInvoker(relic, out _);

    public static void AfterObtained(RelicModel relic, RunContext context)
    {
        if (Registry.TryGetRegisteredInvoker(relic, out var handler))
        {
            handler(relic, context);
        }
    }

    private static void HandleGlassEye(GlassEye relic, RunContext context)
    {
        var player = relic.Owner;
        CardRarity[] rarities =
        [
            CardRarity.Common,
            CardRarity.Common,
            CardRarity.Uncommon,
            CardRarity.Uncommon,
            CardRarity.Rare
        ];

        List<Reward> rewards = [];
        foreach (var rarity in rarities)
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds(
                    [player.Character.CardPool],
                    card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification);
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void HandleHeftyTablet(HeftyTablet relic, RunContext context)
    {
        var options = new CardCreationOptions(
                [relic.Owner.Character.CardPool],
                CardCreationSource.Other,
                CardRarityOddsType.Uniform,
                card => card.Rarity == CardRarity.Rare)
            .WithFlags(CardCreationFlags.NoUpgradeRoll);
        GenerateChoices(context, relic, relic.DynamicVars.Cards.IntValue, options);
    }

    private static void HandleLeadPaperweight(LeadPaperweight relic, RunContext context)
    {
        var options = new CardCreationOptions(
            [ModelDb.CardPool<ColorlessCardPool>()],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter);
        GenerateChoices(context, relic, 2, options);
    }

    private static void HandleMassiveScroll(MassiveScroll relic, RunContext context)
    {
        var options = new CardCreationOptions(
            [relic.Owner.Character.CardPool, ModelDb.CardPool<ColorlessCardPool>()],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter,
            card => card.MultiplayerConstraint == CardMultiplayerConstraint.MultiplayerOnly);
        GenerateChoices(context, relic, 3, options);
    }

    // These relics open a card selector directly. Stop before the choice and subsequent deck changes.
    private static void GenerateChoices(
        RunContext context,
        RelicModel relic,
        int count,
        CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, relic.Owner, count, options);
        context.Record(new CardsGenerated([.. cards.Select(result => result.Card)]));
    }

    private static void HandleOrrery(Orrery relic, RunContext context)
    {
        var player = relic.Owner;
        var options = new CardCreationOptions(
            [player.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter);
        List<Reward> rewards = [];
        for (var i = 0; i < relic.DynamicVars.Cards.IntValue; i++)
        {
            rewards.Add(CardRewardMirrors.Create(context, options, 3, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }
}
