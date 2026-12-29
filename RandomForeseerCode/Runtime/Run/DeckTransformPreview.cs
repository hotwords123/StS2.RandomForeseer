using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Factories;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Random;
using RandomForeseer.Common;
using RandomForeseer.Runtime.Run.Mirrors;
using RandomForeseer.Runtime.Run.Mirrors.Hooks;

namespace RandomForeseer.Runtime.Run;

/// <summary>Possible replacements of one deck card, indexed by its position in the selection order.</summary>
internal sealed record DeckTransformChoice(CardModel Original, IReadOnlyList<CardModel> Replacements);

internal static class DeckTransformPreview
{
    /// <summary>Simulates a fixed number of transformations using the prediction's RNG.</summary>
    /// <remarks>For an unresolved choice, assume the player confirms the full selection.</remarks>
    public static void TransformFromDeck(
        RunContext context,
        Player player,
        int count,
        Rng rng,
        bool upgrade = false)
    {
        var cards = CardSelectCmdMirrors.FromDeckForTransformation(
            context,
            player,
            new CardSelectorPrefs(CardSelectorPrefs.TransformSelectionPrompt, count),
            out var isSelectionDetermined);
        if (!isSelectionDetermined)
        {
            var choices = Calculate(context, cards, count, rng, upgrade);
            context.Record(new DeckTransformChoicesGenerated(choices));

            // Calculate rolls on clones. Later pickups still need one draw per confirmed card.
            rng.Advance(count);
            return;
        }

        // Resolve each card in deck order. Astrolabe upgrades the replacement before deck entry.
        foreach (var card in cards)
        {
            var replacement = CardFactoryMirrors.CreateRandomCardForTransform(context, card, rng);
            if (upgrade)
            {
                CardCmdMirrors.Upgrade(context, replacement);
            }

            CardCmdMirrors.Transform(context, [new CardTransformation(card, replacement)], rng: null);
        }
    }

    /// <summary>Predicts each candidate at every pick position without consuming the selection's RNG.</summary>
    /// <remarks>Supply cards from one prediction player. Repeated results share a read-only preview.</remarks>
    public static IReadOnlyList<DeckTransformChoice> Calculate(
        RunContext context,
        IReadOnlyList<CardModel> candidates,
        int count,
        Rng rng,
        bool upgrade = false)
    {
        // Vanilla gives the same player identical ordered options for every copy of a card ID.
        // Mods that vary transformation options by instance would need a more specific cache key.
        Dictionary<ModelId, IReadOnlyList<CardModel>> replacementsById = [];
        Dictionary<CardModel, CardModel> previews = [];
        List<DeckTransformChoice> choices = [];
        foreach (var original in candidates)
        {
            context.RequirePredictionCard(original);
            if (!replacementsById.TryGetValue(original.Id, out var replacements))
            {
                replacements = CalculateReplacements(original);
                replacementsById.Add(original.Id, replacements);
            }

            choices.Add(new DeckTransformChoice(original, replacements));
        }

        return choices;

        IReadOnlyList<CardModel> CalculateReplacements(CardModel original)
        {
            var options = CardFactory.GetDefaultTransformationOptions(original, isInCombat: false).ToArray();
            // Each transformation draws once, regardless of which card occupied the previous position.
            var rolls = rng.Clone();
            var replacements = new CardModel[count];
            for (var i = 0; i < count; i++)
            {
                var result = rolls.NextItem(options)!;
                if (!previews.TryGetValue(result, out var preview))
                {
                    preview = CardPreviewUtils.CreateCard(result, original.Owner);
                    if (upgrade)
                    {
                        CardCmdMirrors.Upgrade(context, preview);
                    }

                    preview = ModifyCardBeingAddedToDeckMirrors.Invoke(context, preview, out _);
                    previews.Add(result, preview);
                }

                replacements[i] = preview;
            }

            return replacements;
        }
    }
}
