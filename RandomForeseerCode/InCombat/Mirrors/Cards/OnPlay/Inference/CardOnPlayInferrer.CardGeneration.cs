using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using STS2RitsuLib.Utils.HarmonyIl;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo GenerateMethod =
        typeof(CardOnPlayInferrer).GetMethod(nameof(Generate), ReflectionFlags.NonPublicStatic)!;

    private static readonly MethodInfo ListAdd = typeof(List<CardModel>).GetMethod(nameof(List<>.Add))!;

    private void AddGeneration(int index, PlayStep generate)
    {
        if (Flow.ExecutesOnce(index))
        {
            AddStep(index, generate);
        }
        else if (TryMatchCountedLoop(index, out var iterations))
        {
            AddStep(index, (card, context) =>
            {
                // Generation hooks run between insertions. This template assumes they cannot change the loop bound.
                var count = iterations(card);
                for (var i = 0; i < count; i++)
                {
                    generate(card, context);
                }
            });
        }
    }

    private bool MatchesOwnerShiv(int index)
    {
        var code = Body.Instructions;
        var cursor = index - 1;
        // Shiv.CreateInHand(Owner, CombatState, creator: null) creates one card.
        return cursor >= 0 && code[cursor--].opcode == OpCodes.Ldnull &&
               TryReadCall(code, ref cursor, CardCombatStateGetter) &&
               TryReadReceiver(ref cursor) &&
               TryReadOwnerPlayer(ref cursor) &&
               IsStraightLine(code, cursor + 1, index);
    }

    private static void GenerateShiv(CardModel _, CardOnPlayMirrorContext context)
    {
        if (!context.Simulator.IsOverOrEnding)
        {
            Generate<Shiv>(context, PileType.Hand, CardPilePosition.Bottom, 1);
        }
    }

    private static void Generate<T>(
        CardOnPlayMirrorContext context,
        PileType pile,
        CardPilePosition position,
        int count)
        where T : CardModel
    {
        var owner = context.PreviewCard.Owner;
        context.Simulator.CreateAndAddGeneratedCardsToCombat<T>(owner, pile, count, owner, position);
    }

    private bool TryMatchCardGeneration(
        int index,
        MethodInfo method,
        [NotNullWhen(true)] out PlayStep? action)
    {
        action = null;
        var batch = method.Name == nameof(CardPileCmd.AddGeneratedCardsToCombat);
        var code = Body.Instructions;
        var cursor = index - 1;
        if (index < 4 ||
            method.GetParameters() is not [var cards, var pile, var creator, var position] ||
            cards.ParameterType != (batch ? typeof(IEnumerable<CardModel>) : typeof(CardModel)) ||
            pile.ParameterType != typeof(PileType) ||
            creator.ParameterType != typeof(Player) ||
            position.ParameterType != typeof(CardPilePosition) ||
            !HarmonyIl.TryGetInt32(code[cursor--], out var positionValue) ||
            !TryReadOwnerPlayer(ref cursor) ||
            cursor < 1 || !HarmonyIl.TryGetInt32(code[cursor--], out var pileValue))
        {
            return false;
        }

        var destination = (PileType)pileValue;
        var insertion = (CardPilePosition)positionValue;
        if (!destination.IsCombatPile() ||
            insertion is not (CardPilePosition.Bottom or CardPilePosition.Top or CardPilePosition.Random))
        {
            return false;
        }

        Type? type;
        Func<CardModel, int>? count = static _ => 1;
        if (batch)
        {
            if (!TryReadGenerationBatch(cursor, index, out type, out count))
            {
                return false;
            }
        }
        else
        {
            // A single card can be passed directly or stored and immediately reloaded.
            if (cursor >= 1 &&
                HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var local) &&
                HarmonyIl.TryGetLocalStoreIndex(code[cursor - 1], out var store) && store == local)
            {
                cursor -= 2;
            }

            if (!TryReadCreatedCard(ref cursor, out type) ||
                !IsStraightLine(code, cursor + 1, index))
            {
                return false;
            }
        }

        var generate = GenerateMethod
            .MakeGenericMethod(type)
            .CreateDelegate<Action<CardOnPlayMirrorContext, PileType, CardPilePosition, int>>();
        action = (card, context) => generate(context, destination, insertion, count(card));
        return true;
    }

    private bool TryReadCreatedCard(ref int cursor, [NotNullWhen(true)] out Type? type)
    {
        type = null;
        var code = Body.Instructions;
        if (cursor < 0 || !HarmonyIl.TryGetCalledMethod(code[cursor--], out var create) ||
            create.DeclaringType != typeof(ICombatState) ||
            create.Name != nameof(ICombatState.CreateCard) ||
            create.GetGenericArguments() is not [var cardType] || !typeof(CardModel).IsAssignableFrom(cardType) ||
            create.GetParameters() is not [var owner] || owner.ParameterType != typeof(Player) ||
            !TryReadOwnerPlayer(ref cursor) ||
            !TryReadCall(code, ref cursor, CardCombatStateGetter) ||
            !TryReadReceiver(ref cursor))
        {
            return false;
        }

        type = cardType;
        return true;
    }

    private bool TryReadGenerationBatch(
        int load,
        int call,
        [NotNullWhen(true)] out Type? type,
        [NotNullWhen(true)] out Func<CardModel, int>? count)
    {
        type = null;
        count = null;
        var code = Body.Instructions;
        if (!HarmonyIl.TryGetLocalLoadIndex(code[load], out var list) ||
            !IsStraightLine(code, load, call))
        {
            return false;
        }

        // Follow the command's list back to list.Add(CombatState.CreateCard<T>(Owner)).
        // A later store can reuse the same local for a different batch. We assume the matched loop
        // supplies the whole batch. Other mutations of the same list can change its contents.
        for (var i = load - 1; i > 0; i--)
        {
            if (HarmonyIl.TryGetLocalStoreIndex(code[i], out var store) && store == list)
            {
                break;
            }

            var cursor = i - 1;
            if (Calls(code, i, ListAdd) &&
                TryReadCreatedCard(ref cursor, out type) &&
                cursor >= 0 &&
                HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var receiver) && receiver == list)
            {
                return TryMatchCountedLoop(i, out count);
            }
        }

        return false;
    }
}
