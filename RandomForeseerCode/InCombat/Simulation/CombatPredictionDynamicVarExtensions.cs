using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using RandomForeseer.Common;
using RandomForeseer.InCombat.Mirrors.Cards;
using RandomForeseer.Telemetry;
using STS2RitsuLib.Cards.DynamicVars;

namespace RandomForeseer.InCombat.Simulation;

internal static class CombatPredictionDynamicVarExtensions
{
    private delegate DynamicVar GetDynamicVarDelegate(CalculatedVar calculatedVar);

    private static readonly GetDynamicVarDelegate GetBaseVar =
        AccessTools.Method(typeof(CalculatedVar), "GetBaseVar").CreateDelegate<GetDynamicVarDelegate>();

    private static readonly GetDynamicVarDelegate GetExtraVar =
        AccessTools.Method(typeof(CalculatedVar), "GetExtraVar").CreateDelegate<GetDynamicVarDelegate>();

    public static decimal InvokeCalculate(
        this DynamicVar dynamicVar,
        CombatPredictionSimulator simulator,
        PredictedCard card,
        Creature? target)
    {
        return dynamicVar switch
        {
            CalculatedVar calculatedVar =>
                calculatedVar.InvokeCalculate(simulator, card, target),
            IComputedDynamicVar computedDynamicVar =>
                computedDynamicVar.InvokeCalculate(simulator, card, target),
            _ => dynamicVar.BaseValue
        };
    }

    public static decimal InvokeCalculate(
        this CalculatedVar calculatedVar,
        CombatPredictionSimulator simulator,
        PredictedCard card,
        Creature? target)
    {
        using var _ = simulator.PushActionSource(card.Original, PredictionActionKind.DynamicVariableCalculation);

        var baseVar = GetBaseVar(calculatedVar);
        var extraVar = GetExtraVar(calculatedVar);
        var multiplier = CalculateMultiplier(simulator, card, calculatedVar, target);
        return baseVar.BaseValue + extraVar.BaseValue * multiplier;
    }

    public static decimal InvokeCalculate(
        this IComputedDynamicVar computedDynamicVar,
        CombatPredictionSimulator simulator,
        PredictedCard card,
        Creature? target)
    {
        using var _ = simulator.PushActionSource(card.Original, PredictionActionKind.DynamicVariableCalculation);
        simulator.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);

        try
        {
            var name = ((DynamicVar)computedDynamicVar).Name;
            if (card.Original.DynamicVars.TryGetValue(name, out var original) &&
                original is IComputedDynamicVar originalVar)
            {
                return originalVar.Calculate(target);
            }

            return computedDynamicVar.Calculate(target);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"IComputedDynamicVar calculation failed: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_dynamic_var_prediction",
                "calculate",
                GetTelemetryContext(card, (DynamicVar)computedDynamicVar, target));
            return 0m;
        }
    }

    private static decimal CalculateMultiplier(
        CombatPredictionSimulator simulator,
        PredictedCard card,
        CalculatedVar calculatedVar,
        Creature? target)
    {
        if (CalculatedVarMirrors.TryCalculateMultiplier(
                simulator,
                card,
                calculatedVar.Name,
                target,
                out var multiplier))
        {
            return multiplier;
        }

        simulator.History.RecordRisk(PredictionRiskReason.MethodMirrorIncomplete);
        try
        {
            // Detached previews lack the pile identity and CombatState expected by live callbacks.
            return calculatedVar._multiplierCalc!(card.Original, target);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"CalculatedVar multiplier calculation failed: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "combat_dynamic_var_prediction",
                "calculate_multiplier",
                GetTelemetryContext(card, calculatedVar, target));
            return 0m;
        }
    }

    private static object GetTelemetryContext(PredictedCard card, DynamicVar dynamicVar, Creature? target)
    {
        return new
        {
            Card = TelemetryContext.ForModel(card.Original),
            DynamicVar = dynamicVar.Name,
            DynamicVarType = TelemetryContext.ForType(dynamicVar.GetType()),
            Target = target is null ? null : TelemetryContext.ForCreature(target)
        };
    }
}
