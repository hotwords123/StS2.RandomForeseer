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
            var replacements = Calculate(context, cards, count, rng, upgrade);
            context.Record(new DeckTransformChoicesGenerated(replacements));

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

    /// <summary>Predicts replacements by original card ID and pick position without consuming the selection's RNG.</summary>
    /// <remarks>
    /// Supply cards from one prediction player. Vanilla gives every copy of an ID the same ordered options.
    /// Cards without legal options are omitted. Repeated results share a read-only preview.
    /// </remarks>
    public static IReadOnlyDictionary<ModelId, IReadOnlyList<CardModel>> Calculate(
        RunContext context,
        IEnumerable<CardModel> candidates,
        int count,
        Rng rng,
        bool upgrade = false)
    {
        Dictionary<ModelId, IReadOnlyList<CardModel>> replacementsById = [];
        Dictionary<CardModel, CardModel> previews = [];
        foreach (var original in candidates)
        {
            context.RequirePredictionCard(original);
            if (!replacementsById.ContainsKey(original.Id) &&
                TryCalculateReplacements(original, out var replacements))
            {
                replacementsById.Add(original.Id, replacements);
            }
        }

        return replacementsById;

        bool TryCalculateReplacements(CardModel original, out CardModel[] replacements)
        {
            replacements = [];
            CardModel[] options;
            try
            {
                options = CardFactory.GetDefaultTransformationOptions(original, isInCombat: false).ToArray();
            }
            catch (InvalidOperationException)
            {
                // A modded card can pass deck selection even when vanilla filters out its entire pool.
                return false;
            }

            if (options.Length == 0)
            {
                return false;
            }

            // Each transformation draws once, regardless of which card occupied the previous position.
            var rolls = rng.Clone();
            replacements = new CardModel[count];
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

            return true;
        }
    }
}
