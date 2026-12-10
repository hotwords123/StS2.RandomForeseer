using System.Reflection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Inference;
using RandomForeseer.Telemetry;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Cards.OnPlay.Inference;

using CardOnPlayAction = Action<CardModel, CardOnPlayMirrorContext>;

/// <summary>
/// Infers simple, directly invoked vanilla command templates from an unregistered <see cref="CardModel.OnPlay" />.
/// </summary>
internal sealed partial class CardOnPlayInferrer(HarmonyIlMethodBody body) : EffectInferenceIl(body, typeof(CardModel))
{
    private delegate void PlayStep(CardModel card, CardOnPlayMirrorContext context, decimal[] captures);

    private readonly List<(int Index, PlayStep Run)> _steps = [];
    private readonly Dictionary<int, int> _captureSlots = [];

    public static CardOnPlayAction? Infer(Type runtimeType, MethodInfo overrideMethod)
    {
        if (!CompatibilityUtils.IsPredictionAllowedForType(runtimeType))
        {
            return null;
        }

        HarmonyIlMethodBody methodBody;
        try
        {
            methodBody = overrideMethod.GetOriginalIl();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn(
                $"Could not inspect original OnPlay IL for inferred card mirror {runtimeType.FullName}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "card_on_play_inferrer",
                "read_original_il",
                TelemetryContext.ForModel(runtimeType));
            return null;
        }

        return new CardOnPlayInferrer(methodBody).BuildAction();
    }

    private CardOnPlayAction? BuildAction()
    {
        for (var i = 0; i < Body.Instructions.Count; i++)
        {
            if (HarmonyIl.TryGetCalledMethod(Body.Instructions[i], out var method))
            {
                MatchCall(i, method);
            }
        }

        if (_steps.Count == 0)
        {
            return null;
        }

        // Captures are discovered at their consumer. Run each read at its original store.
        // The cached handler retains only the ordered steps and the number of per-play slots.
        var steps = _steps.OrderBy(step => step.Index).Select(step => step.Run).ToArray();
        var captureCount = _captureSlots.Count;
        return (card, context) =>
        {
            var captures = captureCount == 0 ? [] : new decimal[captureCount];
            foreach (var step in steps)
            {
                step(card, context, captures);
            }
        };
    }

    private void MatchCall(int index, MethodInfo method)
    {
        if (method.DeclaringType == typeof(AttackCommand) && method.Name == nameof(AttackCommand.Execute))
        {
            AddStep(index, GeneralCardMirrors.GeneralAttackOnPlay);
            return;
        }

        if (method.DeclaringType == typeof(CreatureCmd) && method.Name == nameof(CreatureCmd.GainBlock))
        {
            AddStep(index, GeneralCardMirrors.GeneralBlockOnPlay);
            return;
        }

        var isDraw = method.DeclaringType == typeof(CardPileCmd) && method.Name == nameof(CardPileCmd.Draw);
        var isPower = method.DeclaringType == typeof(PowerCmd) && method.Name == nameof(PowerCmd.Apply);
        var isSummon = method == SummonOstyMethod;
        if ((!isDraw && !isPower && !isSummon) || !Flow.ExecutesOnce(index))
        {
            return;
        }

        if (isDraw && TryMatchOwnerDraw(index, method, out var draw))
        {
            AddStep(index, draw);
        }
        else if (isPower && TryMatchPowerApplication(index, method, out var power))
        {
            AddPower(index, power);
        }
        else if (isSummon && MatchesOwnerSummon(index))
        {
            AddStep(index, static (card, context) =>
                context.Simulator.SummonOsty(card.Owner, card.DynamicVars.Summon.BaseValue));
        }
    }

    private void AddStep(int index, CardOnPlayAction action) =>
        _steps.Add((index, (card, context, _) => action(card, context)));

    private void AddPower(int index, PowerApplicationRecipe power)
    {
        var read = power.Amount.Read;
        var slot = -1;
        if (power.CaptureIndex >= 0)
        {
            if (!Flow.ExecutesOnce(power.CaptureIndex))
            {
                return;
            }

            if (!_captureSlots.TryGetValue(power.CaptureIndex, out slot))
            {
                slot = _captureSlots.Count;
                _captureSlots.Add(power.CaptureIndex, slot);
                _steps.Add((power.CaptureIndex, (card, _, captures) => captures[slot] = read(card.DynamicVars)));
            }
        }

        var apply = power.BindApply();
        _steps.Add((index, (card, context, captures) =>
            apply(context, slot < 0 ? read(card.DynamicVars) : captures[slot])));
    }
}
