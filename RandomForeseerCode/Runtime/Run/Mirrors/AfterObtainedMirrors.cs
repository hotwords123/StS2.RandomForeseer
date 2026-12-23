using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Extensions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Models.Enchantments;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Models.Relics;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rewards;
using MegaCrit.Sts2.Core.Runs;
using RandomForeseer.Common;
using RandomForeseer.Common.Mirrors;
using RandomForeseer.Runtime.Mirrors;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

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
        Registry.Register<Astrolabe>(HandleAstrolabe);
        Registry.Register<BeautifulBracelet>(HandleBeautifulBracelet);
        Registry.Register<CallingBell>(HandleCallingBell);
        Registry.Register<Cauldron>(HandleCauldron);
        Registry.Register<CursedPearl>(HandleCursedPearl);
        Registry.Register<DistinguishedCape>(HandleDistinguishedCape);
        Registry.Register<DowsingRod>(HandleDowsingRod);
        Registry.Register<FragrantMushroom>(HandleFragrantMushroom);
        Registry.Register<GlassEye>(HandleGlassEye);
        Registry.Register<HeftyTablet>(HandleHeftyTablet);
        Registry.Register<Kaleidoscope>(HandleKaleidoscope);
        Registry.Register<LargeCapsule>(HandleLargeCapsule);
        Registry.Register<LeadPaperweight>(HandleLeadPaperweight);
        Registry.Register<LeafyPoultice>(HandleLeafyPoultice);
        Registry.Register<LostCoffer>(HandleLostCoffer);
        Registry.Register<MassiveScroll>(HandleMassiveScroll);
        Registry.Register<NeowsSacrifice>(HandleNeowsSacrifice);
        Registry.Register<NeowsTalisman>(HandleNeowsTalisman);
        Registry.Register<NeowsTorment>(HandleNeowsTorment);
        Registry.Register<NewLeaf>(HandleNewLeaf);
        Registry.Register<Orrery>(HandleOrrery);
        Registry.Register<PandorasBox>(HandlePandorasBox);
        Registry.Register<PhialHolster>(HandlePhialHolster);
        Registry.Register<Pomander>(HandlePomander);
        Registry.Register<PrecariousShears>(HandlePrecariousShears);
        Registry.Register<PreciseScissors>(HandlePreciseScissors);
        Registry.Register<SandCastle>(HandleSandCastle);
        Registry.Register<ScrollBoxes>(HandleScrollBoxes);
        Registry.Register<SeaGlass>(HandleSeaGlass);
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

    private static void HandleAstrolabe(Astrolabe relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var rng = player.PlayerRng.Transformations;
        var count = relic.DynamicVars.Cards.IntValue;
        var cards = CardSelectCmdMirrors.FromDeckForTransformation(
            context,
            player,
            count,
            out var isSelectionDetermined);
        if (!isSelectionDetermined)
        {
            var choices = DeckTransformPreview.Calculate(context, cards, count, rng, upgrade: true);
            context.Record(new DeckTransformChoicesGenerated(choices));
            return;
        }

        foreach (var card in cards)
        {
            var replacement = CardFactoryMirrors.CreateRandomCardForTransform(context, card, rng);
            CardCmdMirrors.Upgrade(context, replacement);
            CardCmdMirrors.Transform(context, [new CardTransformation(card, replacement)], rng: null);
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

    private static void HandleCursedPearl(CursedPearl relic, RunContext context)
    {
        // The subsequent gold gain does not affect the remaining Neow pickups.
        CardPileCmdMirrors.AddCurseToDeck<Greed>(context, relic.Owner);
    }

    private static void HandleDistinguishedCape(DistinguishedCape relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        AddRandomCurses(context, player, relic.DynamicVars[DistinguishedCape._cursesKey].IntValue);

        for (var i = 0; i < relic.DynamicVars.Cards.IntValue; i++)
        {
            CardPileCmdMirrors.AddToDeck(context, context.CreateCard<Apparition>(player));
        }
    }

    /// <summary>
    /// Shared draw without replacement in <see cref="DistinguishedCape.AfterObtained"/> and <see cref="NeowsBones.AfterObtained"/>.
    /// </summary>
    public static void AddRandomCurses(RunContext context, Player player, int count)
    {
        context.RequirePredictionPlayer(player);
        var curses = ModelDb.CardPool<CurseCardPool>()
            .GetUnlockedCards(player.UnlockState, context.RunState.CardMultiplayerConstraint)
            .Where(card => card.CanBeGeneratedByModifiers)
            .OrderBy(card => card.Id)
            .ToList();
        for (var i = 0; i < count; i++)
        {
            var curse = player.PlayerRng.NonCombatGeneration.NextItem(curses)
                        ?? throw context.Unsupported("No eligible curse remains.");
            curses.Remove(curse);
            CardPileCmdMirrors.AddToDeck(context, context.CreateCard(curse, player), isRandom: true);
        }
    }

    private static void HandleDowsingRod(DowsingRod relic, RunContext context) =>
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard<Dowsing>(relic.Owner));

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

    private static void HandleHeftyTablet(HeftyTablet relic, RunContext context)
    {
        GenerateChoices(context, relic, relic.DynamicVars.Cards.IntValue, RareCharacterCardOptions(relic));
        // Injury enters the deck even if the player skips the rare card.
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard<Injury>(relic.Owner));
    }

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

    private static void HandleLeafyPoultice(LeafyPoultice relic, RunContext context)
    {
        if (context.RelicWithOtherPendingReward != relic &&
            !context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        // Skip max HP loss and any resulting damage. Assume the player survives to transform the cards.
        // Assume earlier unresolved picks leave enough basic Strikes and Defends.
        var player = relic.Owner;
        var basics = player.Deck.Cards.Where(card => card.Rarity == CardRarity.Basic).ToList();
        List<CardTransformation> changes = [];
        if (basics.FirstOrDefault(card => card.Tags.Contains(CardTag.Strike)) is { } strike)
        {
            changes.Add(new CardTransformation(strike));
        }

        if (basics.FirstOrDefault(card => card.Tags.Contains(CardTag.Defend)) is { } defend)
        {
            changes.Add(new CardTransformation(defend));
        }

        CardCmdMirrors.Transform(context, changes, player.PlayerRng.Transformations);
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

    // The selector leaves the chosen card unresolved. Callers can still apply guaranteed deck changes.
    private static void GenerateChoices(
        RunContext context,
        RelicModel relic,
        int count,
        CardCreationOptions options)
    {
        var cards = CardFactoryMirrors.CreateForReward(context, relic.Owner, count, options);
        context.Record(new DeckCardChoicesGenerated([.. cards.Select(result => result.Card)]));
    }

    private static void HandleNeowsSacrifice(NeowsSacrifice relic, RunContext context)
    {
        var player = relic.Owner;
        var potion = PotionFactoryMirrors.CreatePreview(ModelDb.Potion<Ambergris>());
        PotionCmdMirrors.TryToProcure(context, potion, player);
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard<Guilty>(player));
    }

    private static void HandleNeowsTalisman(NeowsTalisman relic, RunContext context)
    {
        // Vanilla picks the last matching basics even if an earlier copy is still upgradable.
        var basics = relic.Owner.Deck.Cards.Where(card => card.Rarity == CardRarity.Basic).ToList();
        var strike = basics.LastOrDefault(card => card.Tags.Contains(CardTag.Strike));
        var defend = basics.LastOrDefault(card => card.Tags.Contains(CardTag.Defend));
        if (strike != null)
        {
            CardCmdMirrors.Upgrade(context, strike);
        }

        if (defend != null)
        {
            CardCmdMirrors.Upgrade(context, defend);
        }
    }

    private static void HandleNeowsTorment(NeowsTorment relic, RunContext context) =>
        CardPileCmdMirrors.AddToDeck(context, context.CreateCard<NeowsFury>(relic.Owner));

    private static void HandleNewLeaf(NewLeaf relic, RunContext context)
    {
        if (context.RelicWithOtherPendingReward != relic &&
            !context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var rng = player.PlayerRng.Transformations;
        var count = relic.DynamicVars.Cards.IntValue;
        var cards = CardSelectCmdMirrors.FromDeckForTransformation(
            context,
            player,
            count,
            out var isSelectionDetermined);
        if (!isSelectionDetermined)
        {
            var choices = DeckTransformPreview.Calculate(context, cards, count, rng);
            context.Record(new DeckTransformChoicesGenerated(choices));

            // The preview uses cloned rolls. New Leaf itself consumes one roll for its mandatory pick.
            rng.Advance(count);
            return;
        }

        foreach (var card in cards)
        {
            CardCmdMirrors.Transform(context, [new CardTransformation(card)], rng);
        }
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

    private static void HandlePandorasBox(PandorasBox relic, RunContext context)
    {
        if (!context.AllowOrRecordRisk(PredictionFairness.UnfairInSingleplayer))
        {
            return;
        }

        var player = relic.Owner;
        var originals = player.Deck.Cards
            .Where(card => card.IsBasicStrikeOrDefend && card.IsRemovable)
            .ToList();
        var changes = originals.Select(card => new CardTransformation(
            card,
            CardFactoryMirrors.CreateRandomCardForTransform(context, card, player.PlayerRng.Transformations)));
        CardCmdMirrors.Transform(context, changes, null);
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

    private static void HandlePomander(Pomander relic, RunContext context)
    {
        var cards = CardSelectCmdMirrors.FromDeckForUpgrade(context, relic.Owner, relic.DynamicVars.Cards.IntValue);
        foreach (var card in cards)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }

    private static void HandlePrecariousShears(PrecariousShears relic, RunContext context)
    {
        // Skip the damage after removal. Assume the player survives.
        RemoveFromDeck(relic, context);
    }

    private static void HandlePreciseScissors(PreciseScissors relic, RunContext context)
    {
        RemoveFromDeck(relic, context);
    }

    private static void RemoveFromDeck(RelicModel relic, RunContext context)
    {
        var cards = CardSelectCmdMirrors.FromDeckForRemoval(context, relic.Owner, relic.DynamicVars.Cards.IntValue);
        foreach (var card in cards)
        {
            // Mirrors CardPileCmd.RemoveFromDeck.
            CardPileMirrors.RemoveInternal(context, relic.Owner.Deck, card);
            card.HasBeenRemovedFromState = true;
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

    private static void HandleScrollBoxes(ScrollBoxes relic, RunContext context)
    {
        var player = relic.Owner;
        var bundles = GenerateRandomBundles(context, player, player.PlayerRng.Rewards)
            .ConvertAll(IReadOnlyList<CardModel> (bundle) =>
                [.. bundle.Select(card => context.CreateCard(card, player))]);

        context.Record(new DeckCardChoicesGenerated(bundles, ChooseWholeGroup: true));
    }

    /// <summary>Mirrors <see cref="ScrollBoxes.GenerateRandomBundles"/>.</summary>
    private static List<IReadOnlyList<CardModel>> GenerateRandomBundles(RunContext context, Player player, Rng rng)
    {
        // The vanilla generator calls Hook directly, bypassing the prediction listener filter and registry.
        var pool = ScrollBoxes.GetCardPool(player.Character);
        var commonOptions = CreateOptions(CardRarity.Common);
        var uncommonOptions = CreateOptions(CardRarity.Uncommon);
        var commons = commonOptions.GetPossibleCards(player).ToList();
        var uncommons = uncommonOptions.GetPossibleCards(player).ToList();

        HashSet<ModelId> used = [];
        List<IReadOnlyList<CardModel>> bundles = [];
        for (var i = 0; i < 2; i++)
        {
            if (player.Character is Defect && rng.NextInt(100) < ScrollBoxes._clawBundleChancePercent)
            {
                var claw = ModelDb.Card<Claw>();
                bundles.Add([claw, claw, claw]);
                continue;
            }

            var available = commons.Where(card => !used.Contains(card.Id)).ToList();
            var first = Draw(available);
            var second = Draw(available);
            var uncommon = Draw(uncommons.Where(card => !used.Contains(card.Id)).ToList());
            bundles.Add([first, second, uncommon]);
        }

        return bundles;

        CardCreationOptions CreateOptions(CardRarity rarity)
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds([pool], card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification);
            return CardRewardHookMirrors.ModifyCardRewardCreationOptions(context, player, options);
        }

        CardModel Draw(List<CardModel> candidates)
        {
            var card = rng.NextItem(candidates)
                       ?? throw context.Unsupported("No eligible card remains for Scroll Boxes.");
            candidates.Remove(card);
            used.Add(card.Id);
            return card;
        }
    }

    private static void HandleSeaGlass(SeaGlass relic, RunContext context)
    {
        var pool = (relic.Character ?? ModelDb.Character<Ironclad>()).CardPool;
        var count = relic.DynamicVars.Cards.IntValue / 3;
        List<IReadOnlyList<CardModel>> groups = [];
        foreach (var rarity in new[] { CardRarity.Common, CardRarity.Uncommon, CardRarity.Rare })
        {
            var options = CardCreationOptions.ForNonCombatWithUniformOdds([pool], card => card.Rarity == rarity)
                .WithFlags(CardCreationFlags.NoRarityModification | CardCreationFlags.NoCardPoolModifications);
            var cards = CardFactoryMirrors.CreateForReward(context, relic.Owner, count, options);
            groups.Add([.. cards.Select(result => result.Card)]);
        }

        // The grid allows individual picks from all three groups.
        context.Record(new DeckCardChoicesGenerated(groups));
    }

    private static void HandleSmallCapsule(SmallCapsule relic, RunContext context)
    {
        var player = relic.Owner;
        var reward = RelicRewardMirrors.Create(player);
        RewardsCmdMirrors.OfferCustom(context, player, [reward]);

        // The offer can be skipped. Predict taking the already rolled relic and its pickup effects.
        if (reward.Relic is { } offered)
        {
            RelicCmdMirrors.Obtain(context, offered, player);
        }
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

        // The shuffle still consumes one seed, even when an earlier choice makes the targets uncertain.
        if (context.PendingDeckChoice != null)
        {
            return;
        }

        foreach (var card in cards)
        {
            CardCmdMirrors.Upgrade(context, card);
        }
    }
}
