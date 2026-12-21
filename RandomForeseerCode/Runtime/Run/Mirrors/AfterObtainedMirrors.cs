using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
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
        Registry.Register<AlchemicalCoffer>(HandleAlchemicalCoffer);
        Registry.Register<ArcaneScroll>(HandleArcaneScroll);
        Registry.Register<BeautifulBracelet>(HandleBeautifulBracelet);
        Registry.Register<CallingBell>(HandleCallingBell);
        Registry.Register<Cauldron>(HandleCauldron);
        Registry.Register<DistinguishedCape>(HandleDistinguishedCape);
        Registry.Register<FragrantMushroom>(HandleFragrantMushroom);
        Registry.Register<GlassEye>(HandleGlassEye);
        Registry.Register<HeftyTablet>(HandleHeftyTablet);
        Registry.Register<Kaleidoscope>(HandleKaleidoscope);
        Registry.Register<LargeCapsule>(HandleLargeCapsule);
        Registry.Register<LeadPaperweight>(HandleLeadPaperweight);
        Registry.Register<LostCoffer>(HandleLostCoffer);
        Registry.Register<MassiveScroll>(HandleMassiveScroll);
        Registry.Register<Orrery>(HandleOrrery);
        Registry.Register<PhialHolster>(HandlePhialHolster);
        Registry.Register<SandCastle>(HandleSandCastle);
        Registry.Register<SmallCapsule>(HandleSmallCapsule);
        Registry.Register<ToyBox>(HandleToyBox);
        Registry.Register<WarPaint>(HandleWarPaint);
        Registry.Register<Whetstone>(HandleWhetstone);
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

    private static void HandleAlchemicalCoffer(AlchemicalCoffer relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var originalSlotCount = player.MaxPotionCount;
        var slots = relic.DynamicVars[AlchemicalCoffer._potionSlotsKey].IntValue;
        PlayerCmdMirrors.GainMaxPotionCount(context, slots, player);

        var potions = PotionFactoryMirrors.CreateRandomPotionsOutOfCombat(
            player,
            slots,
            player.PlayerRng.NonCombatGeneration);
        for (var i = 0; i < potions.Count; i++)
        {
            var potion = PotionFactoryMirrors.CreatePreview(potions[i]);
            PotionCmdMirrors.TryToProcure(context, potion, player, originalSlotCount + i);
        }
    }

    private static void HandleArcaneScroll(ArcaneScroll relic, RunContext context)
    {
        if (context.RelicWithOtherPendingReward != relic &&
            !context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var cards = CardFactoryMirrors.CreateForReward(
            context,
            relic.Owner,
            relic.DynamicVars.Cards.IntValue,
            RareCharacterCardOptions(relic));
        if (cards.Count > 0)
        {
            CardPileCmdMirrors.AddToDeck(context, cards[0].Card, isRandom: true);
        }
    }

    private static void HandleBeautifulBracelet(BeautifulBracelet relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var swift = ModelDb.Enchantment<Swift>();
        var cards = player.Deck.Cards
            .Where(swift.CanEnchant)
            .TakeRandom(relic.DynamicVars.Cards.IntValue, player.PlayerRng.NonCombatGeneration)
            .ToArray();

        foreach (var card in cards)
        {
            CardCmdMirrors.Enchant<Swift>(context, card, relic.DynamicVars[BeautifulBracelet._swiftKey].IntValue);
        }
    }

    private static void HandleCallingBell(CallingBell relic, RunContext context)
    {
        var player = relic.Owner;
        CardPileCmdMirrors.AddCurseToDeck<CurseOfTheBell>(context, player);
        List<Reward> rewards =
        [
            RelicRewardMirrors.Create(RelicRarity.Common, player),
            RelicRewardMirrors.Create(RelicRarity.Uncommon, player),
            RelicRewardMirrors.Create(RelicRarity.Rare, player)
        ];
        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void HandleCauldron(Cauldron relic, RunContext context)
    {
        List<Reward> rewards = [];
        for (var i = 0; i < relic.DynamicVars[Cauldron._potionsKey].IntValue; i++)
        {
            rewards.Add(PotionRewardMirrors.Create(relic.Owner));
        }

        RewardsCmdMirrors.OfferCustom(context, relic.Owner, rewards);
    }

    private static void HandleDistinguishedCape(DistinguishedCape relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var curses = ModelDb.CardPool<CurseCardPool>()
            .GetUnlockedCards(player.UnlockState, context.RunState.CardMultiplayerConstraint)
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();
        for (var i = 0; i < relic.DynamicVars[DistinguishedCape._cursesKey].IntValue; i++)
        {
            var curse = player.PlayerRng.NonCombatGeneration.NextItem(curses)
                ?? throw context.Unsupported("No eligible curse remains for Distinguished Cape.");
            curses.Remove(curse);
            CardPileCmdMirrors.AddToDeck(context, context.CreateCard(curse, player), isRandom: true);
        }

        for (var i = 0; i < relic.DynamicVars.Cards.IntValue; i++)
        {
            CardPileCmdMirrors.AddToDeck(context, context.CreateCard<Apparition>(player));
        }
    }

    private static void HandleFragrantMushroom(FragrantMushroom relic, RunContext context)
    {
        // Skip the initial damage and its triggers. The preview assumes the player survives to upgrade cards.
        UpgradeRandomCards(context, relic);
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

    private static void HandleHeftyTablet(HeftyTablet relic, RunContext context) =>
        GenerateChoices(context, relic, relic.DynamicVars.Cards.IntValue, RareCharacterCardOptions(relic));

    private static CardCreationOptions RareCharacterCardOptions(RelicModel relic) =>
        new CardCreationOptions(
            [relic.Owner.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.Uniform,
            card => card.Rarity == CardRarity.Rare)
            .WithFlags(CardCreationFlags.NoUpgradeRoll);

    private static void HandleKaleidoscope(Kaleidoscope relic, RunContext context)
    {
        var player = relic.Owner;
        var rerollOptions = CardCreationOptions.ForNonCombatWithDefaultOdds([]);
        List<Reward> rewards = [];
        for (var i = 0; i < relic.DynamicVars.Cards.IntValue; i++)
        {
            var pools = player.UnlockState.CharacterCardPools
                .Where(pool => pool != player.Character.CardPool)
                .ToList()
                .StableShuffle(player.PlayerRng.NonCombatGeneration)
                .Take(3);
            List<CardModel> cards = [];
            foreach (var pool in pools)
            {
                var options = new CardCreationOptions(
                        [pool],
                        CardCreationSource.Other,
                        CardRarityOddsType.RegularEncounter)
                    .WithFlags(CardCreationFlags.NoCardPoolModifications);
                cards.Add(CardFactoryMirrors.CreateForReward(context, player, 1, options).First().Card);
            }

            rewards.Add(CardRewardMirrors.Create(context, cards, CardCreationSource.Other, player, rerollOptions));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void HandleLargeCapsule(LargeCapsule relic, RunContext context)
    {
        if (context.RelicWithOtherPendingReward != relic &&
            !context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        for (var i = 0; i < relic.DynamicVars[LargeCapsule._relicKey].IntValue; i++)
        {
            var next = RelicFactoryMirrors.PullNextRelicForRewardFromFront(context, player);
            RelicCmdMirrors.Obtain(context, next.ToMutable(), player);
        }

        var strike = LargeCapsule.GetStrikeForCharacter(player.Character);
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard(strike, player));
        var defend = LargeCapsule.GetDefendForCharacter(player.Character);
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard(defend, player));
    }

    private static void HandleLeadPaperweight(LeadPaperweight relic, RunContext context)
    {
        var options = new CardCreationOptions(
            [ModelDb.CardPool<ColorlessCardPool>()],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter);
        GenerateChoices(context, relic, 2, options);
    }

    private static void HandleLostCoffer(LostCoffer relic, RunContext context)
    {
        var player = relic.Owner;
        var options = new CardCreationOptions(
            [player.Character.CardPool],
            CardCreationSource.Other,
            CardRarityOddsType.RegularEncounter);
        RewardsCmdMirrors.OfferCustom(
            context,
            player,
            [CardRewardMirrors.Create(context, options, 3, player), PotionRewardMirrors.Create(player)]);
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

    private static void HandlePhialHolster(PhialHolster relic, RunContext context)
    {
        if (context.RelicWithOtherPendingReward != relic &&
            !context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var slots = relic.DynamicVars[PhialHolster._potionSlotsKey].IntValue;
        PlayerCmdMirrors.GainMaxPotionCount(context, slots, player);

        var potions = PotionFactoryMirrors.CreateRandomPotionsOutOfCombat(
            player,
            relic.DynamicVars[PhialHolster._potionCountKey].IntValue,
            player.PlayerRng.NonCombatGeneration);
        foreach (var potion in potions)
        {
            PotionCmdMirrors.TryToProcure(context, PotionFactoryMirrors.CreatePreview(potion), player);
        }
    }

    private static void HandleSandCastle(SandCastle relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        UpgradeRandomCards(context, relic);
    }

    private static void HandleSmallCapsule(SmallCapsule relic, RunContext context)
    {
        RewardsCmdMirrors.OfferCustom(context, relic.Owner, [RelicRewardMirrors.Create(relic.Owner)]);
    }

    private static void HandleToyBox(ToyBox relic, RunContext context)
    {
        var player = relic.Owner;
        List<Reward> rewards = [];
        for (var i = 0; i < relic.DynamicVars[ToyBox._relicsKey].IntValue; i++)
        {
            var offer = RelicFactoryMirrors.PullNextRelicForRewardFromFront(context, player).ToMutable();
            offer.IsWax = true;
            rewards.Add(RelicRewardMirrors.Create(offer, player));
        }

        RewardsCmdMirrors.OfferCustom(context, player, rewards);
    }

    private static void HandleWarPaint(WarPaint relic, RunContext context) =>
        UpgradeRandomCards(context, relic, CardType.Skill);

    private static void HandleWhetstone(Whetstone relic, RunContext context) =>
        UpgradeRandomCards(context, relic, CardType.Attack);

    private static void UpgradeRandomCards(RunContext context, RelicModel relic, CardType? type = null)
    {
        var player = relic.Owner;
        var cards = player.Deck.Cards
            .Where(card => (type == null || card.Type == type) && card.IsUpgradable)
            .ToList()
            .StableShuffle(player.PlayerRng.NonCombatGeneration)
            .Take(relic.DynamicVars.Cards.IntValue);

        foreach (var card in cards)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }
}
