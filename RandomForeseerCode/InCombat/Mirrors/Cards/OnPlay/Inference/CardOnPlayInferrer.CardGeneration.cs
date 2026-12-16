using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Reflection.Emit;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2RitsuLib.Utils.HarmonyIl;
using RandomForeseer.Utils;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

internal sealed partial class CardOnPlayInferrer
{
    private static readonly MethodInfo GenerateMethod =
        typeof(CardOnPlayInferrer).GetMethod(nameof(Generate), ReflectionFlags.NonPublicStatic)!;

    private static readonly MethodInfo ListAdd = typeof(List<CardModel>).GetMethod(nameof(List<>.Add))!;
    private static readonly MethodInfo DecimalLessThan = typeof(decimal).GetMethod("op_LessThan")!;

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
            if (!TryReadGenerationLoop(cursor, index, out type, out count))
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

    private bool TryReadGenerationLoop(
        int load,
        int call,
        [NotNullWhen(true)] out Type? type,
        [NotNullWhen(true)] out Func<CardModel, int>? count)
    {
        type = null;
        count = null;
        var code = Body.Instructions;
        var backEdge = load - 1;
        var cursor = backEdge - 1;
        // The loop compares (decimal)i with a BaseValue, then passes the same list to the command.
        if (load < 2 || !HarmonyIl.TryGetLocalLoadIndex(code[load], out var list) ||
            (code[backEdge].opcode != OpCodes.Brtrue_S && code[backEdge].opcode != OpCodes.Brtrue) ||
            !TryReadCall(code, ref cursor, DecimalLessThan) ||
            !TryReadGenerationCount(ref cursor, out count) ||
            !TryReadCall(code, ref cursor, DecimalFromInt) ||
            cursor < 5 ||
            !HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var counter) || counter == list)
        {
            return false;
        }

        var condition = cursor;
        // list.Add(CombatState.CreateCard<T>(Owner)); i++;
        cursor = condition - 5;
        if (!HarmonyIl.TryGetLocalStoreIndex(code[condition - 1], out var increment) || increment != counter ||
            code[condition - 2].opcode != OpCodes.Add ||
            !HarmonyIl.LoadsInt32(code[condition - 3], 1) ||
            !HarmonyIl.TryGetLocalLoadIndex(code[condition - 4], out var previous) || previous != counter ||
            !TryReadCall(code, ref cursor, ListAdd) ||
            !TryReadCreatedCard(ref cursor, out type) ||
            cursor < 5 ||
            !HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var receiver) || receiver != list)
        {
            return false;
        }

        var body = cursor;
        var start = body - 5;
        // new List<CardModel>(); i = 0; branch to the comparison before the first iteration.
        return code[start].opcode == OpCodes.Newobj &&
               code[start].operand is ConstructorInfo ctor && ctor.DeclaringType == typeof(List<CardModel>) &&
               ctor.GetParameters().Length == 0 &&
               HarmonyIl.TryGetLocalStoreIndex(code[start + 1], out var target) && target == list &&
               HarmonyIl.LoadsInt32(code[start + 2], 0) &&
               HarmonyIl.TryGetLocalStoreIndex(code[start + 3], out var initial) && initial == counter &&
               (code[body - 1].opcode == OpCodes.Br_S || code[body - 1].opcode == OpCodes.Br) &&
               BranchesTo(code, body - 1, condition) &&
               BranchesTo(code, backEdge, body) &&
               IsStraightLine(code, start, body - 2) &&
               IsStraightLine(code, body, condition - 1) &&
               IsStraightLine(code, condition, backEdge - 1) &&
               IsStraightLine(code, load, call) &&
               Flow.ExecutesOnce(start);
    }

    private bool TryReadGenerationCount(ref int cursor, [NotNullWhen(true)] out Func<CardModel, int>? count)
    {
        count = null;
        var code = Body.Instructions;
        if (!TryReadDynamicVarGetter(code, ref cursor, typeof(decimal), out var getter))
        {
            return false;
        }

        // The integer counter starts at zero and runs while it is strictly below the decimal bound.
        if (getter == CardsGetter)
        {
            count = static card => (int)decimal.Ceiling(card.DynamicVars.Cards.BaseValue);
        }
        else if (getter.Name == "get_Item" && cursor >= 0 &&
                 code[cursor].opcode == OpCodes.Ldstr && code[cursor].operand is string key)
        {
            cursor--;
            count = card => (int)decimal.Ceiling(card.DynamicVars[key].BaseValue);
        }
        else
        {
            return false;
        }

        return TryReadDynamicVars(ref cursor);
    }
}
