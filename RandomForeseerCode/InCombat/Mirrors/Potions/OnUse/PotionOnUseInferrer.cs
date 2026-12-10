using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.InCombat.Mirrors.Inference;
using RandomForeseer.Telemetry;
using STS2RitsuLib.Utils.HarmonyIl;

namespace RandomForeseer.InCombat.Mirrors.Potions.OnUse;

using PotionOnUseAction = Action<PotionModel, PotionOnUseMirrorContext>;

/// <summary>Infers direct power applications from an unregistered <see cref="PotionModel.OnUse"/>.</summary>
internal sealed class PotionOnUseInferrer(HarmonyIlMethodBody body) : EffectInferenceIl(body, typeof(PotionModel))
{
    private static readonly MethodInfo CreatureCombatStateGetter =
        AccessTools.PropertyGetter(typeof(Creature), nameof(Creature.CombatState));
    private static readonly MethodInfo ApplyPowerMethod =
        typeof(PotionOnUseInferrer).GetMethod(nameof(ApplyPower), BindingFlags.Static | BindingFlags.NonPublic)!;

    private delegate void ApplyPotionPower(
        PotionOnUseMirrorContext context,
        Target target,
        Creature? applier,
        decimal amount,
        IReadOnlyList<Creature>? capturedEnemies);

    private readonly List<(int Index, Action<PotionOnUseMirrorContext, Captures> Execute)> _steps = [];
    private readonly Dictionary<int, int> _amountSlots = [];
    private readonly Dictionary<int, int> _groupSlots = [];

    public static PotionOnUseAction? Infer(Type runtimeType, MethodInfo overrideMethod)
    {
        HarmonyIlMethodBody methodBody;
        try
        {
            methodBody = overrideMethod.GetOriginalIl();
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn(
                $"Could not inspect original OnUse IL for inferred potion mirror {runtimeType.FullName}: {ex}");
            ModTelemetry.CaptureException(
                ex,
                "potion_on_use_inferrer",
                "read_original_il",
                TelemetryContext.ForModel(runtimeType));
            return null;
        }

        return new PotionOnUseInferrer(methodBody).BuildAction();
    }

    private PotionOnUseAction? BuildAction()
    {
        var code = Body.Instructions;
        for (var index = 0; index < code.Count; index++)
        {
            if (HarmonyIl.TryGetCalledMethod(code[index], out var method) &&
                TryGetPowerApplication(method, out var powerType, out var multipleTargets) &&
                Flow.ExecutesOnce(index))
            {
                MatchPowerApplication(index, powerType, multipleTargets);
            }
        }

        if (_steps.Count == 0)
        {
            return null;
        }

        var steps = _steps.OrderBy(step => step.Index).Select(step => step.Execute).ToArray();
        var amountSlots = _amountSlots.Count;
        var groupSlots = _groupSlots.Count;
        return (_, context) =>
        {
            var captures = new Captures(amountSlots, groupSlots);
            foreach (var execute in steps)
            {
                execute(context, captures);
            }
        };
    }

    private void MatchPowerApplication(int index, Type powerType, bool multipleTargets)
    {
        var code = Body.Instructions;
        if (index < 2 || !HarmonyIl.TryGetInt32(code[index - 1], out var silent) ||
            silent is not (0 or 1) || code[index - 2].opcode != OpCodes.Ldnull)
        {
            return;
        }

        var cursor = index - 3;
        var readApplier = ReadApplier(ref cursor);
        if (readApplier is null ||
            !TryReadPowerAmount(ref cursor, out var amount, out var amountStore) ||
            !TryReadPowerTarget(ref cursor, multipleTargets, out var target, out var groupStore) ||
            !TryReadParameter(ref cursor, 1) ||
            !HasSupportedArgumentFlow(code, cursor + 1, index, nullableGetter: -1) ||
            !DiscardsCommandResult(index) ||
            (amountStore >= 0 && !Flow.ExecutesOnce(amountStore)) ||
            (groupStore >= 0 && !Flow.ExecutesOnce(groupStore)))
        {
            return;
        }

        var amountSlot = -1;
        if (amountStore >= 0 && !_amountSlots.TryGetValue(amountStore, out amountSlot))
        {
            amountSlot = _amountSlots.Count;
            _amountSlots.Add(amountStore, amountSlot);
            _steps.Add((amountStore, (context, captures) =>
                captures.Amounts[amountSlot] = amount.Read(context.Potion.DynamicVars)));
        }

        var groupSlot = -1;
        if (groupStore >= 0 && !_groupSlots.TryGetValue(groupStore, out groupSlot))
        {
            groupSlot = _groupSlots.Count;
            _groupSlots.Add(groupStore, groupSlot);
            _steps.Add((groupStore, (context, captures) =>
                captures.Groups[groupSlot] = context.State.HittableEnemies));
        }

        var apply = ApplyPowerMethod.MakeGenericMethod(powerType).CreateDelegate<ApplyPotionPower>();
        _steps.Add((index, (context, captures) => apply(
            context,
            target,
            readApplier(context),
            amountSlot < 0 ? amount.Read(context.Potion.DynamicVars) : captures.Amounts[amountSlot],
            groupSlot < 0 ? null : captures.Groups[groupSlot])));
    }

    private Func<PotionOnUseMirrorContext, Creature?>? ReadApplier(ref int cursor)
    {
        if (cursor >= 0 && Body.Instructions[cursor].opcode == OpCodes.Ldnull)
        {
            cursor--;
            return static _ => null;
        }

        if (TryReadParameter(ref cursor, 2))
        {
            return static context => context.Target;
        }

        return TryReadOwnerCreature(ref cursor) ? static context => context.Potion.Owner.Creature : null;
    }

    private bool TryReadPowerTarget(ref int cursor, bool multipleTargets, out Target target, out int groupStore)
    {
        groupStore = -1;
        if (multipleTargets)
        {
            target = Target.HittableEnemies;
            return TryReadHittableEnemies(ref cursor) || TryReadCapturedEnemyGroup(ref cursor, out groupStore);
        }

        if (TryReadParameter(ref cursor, 2))
        {
            target = Target.Selected;
            return true;
        }

        target = Target.Owner;
        return TryReadOwnerCreature(ref cursor);
    }

    private bool TryReadHittableEnemies(ref int cursor)
    {
        var code = Body.Instructions;
        var load = cursor;
        if (!TryReadCall(code, ref load, HittableEnemiesGetter) ||
            !TryReadCall(code, ref load, CreatureCombatStateGetter) ||
            (!TryReadOwnerProducer(ref load) && !TryReadStoredOwner(ref load)))
        {
            return false;
        }

        cursor = load;
        return true;
    }

    private bool TryReadOwnerProducer(ref int cursor)
    {
        var load = cursor;
        if (!TryReadOwnerCreature(ref load))
        {
            return false;
        }

        cursor = load;
        return true;
    }

    private bool TryReadStoredOwner(ref int cursor)
    {
        var code = Body.Instructions;
        if (cursor < 0 || !HarmonyIl.TryGetLocalLoadIndex(code[cursor], out var local))
        {
            return false;
        }

        var load = cursor;
        var store = FindLocalStore(code, local);
        var producer = store - 1;
        if (store < 0 || store >= cursor || !TryReadOwnerCreature(ref producer) ||
            !IsStraightLine(code, producer + 1, store) ||
            !Flow.ExecutesOnce(store) ||
            (Body.IsAsyncStateMachineBody &&
             AwaitSites.Any(site => site.AwaitableProducerIndex > store && site.AwaitableProducerIndex < load)))
        {
            return false;
        }

        cursor--;
        return true;
    }

    private bool TryReadCapturedEnemyGroup(ref int cursor, out int store)
    {
        store = -1;
        var code = Body.Instructions;
        if (cursor < 1 || code[cursor].opcode != OpCodes.Ldfld ||
            code[cursor].operand is not FieldInfo field ||
            !typeof(IReadOnlyList<Creature>).IsAssignableFrom(field.FieldType) ||
            !LoadsArgument(code[cursor - 1], 0))
        {
            return false;
        }

        store = FindLiftedFieldStore(field, allowCompletionClear: true);
        var load = store - 1;
        if (store <= 0 || store >= cursor || !TryReadHittableEnemies(ref load) ||
            load < 0 || !LoadsArgument(code[load], 0) || !IsStraightLine(code, load, store))
        {
            return false;
        }

        cursor -= 2;
        return true;
    }

    private static void ApplyPower<T>(
        PotionOnUseMirrorContext context,
        Target target,
        Creature? applier,
        decimal amount,
        IReadOnlyList<Creature>? capturedEnemies)
        where T : PowerModel
    {
        if (target == Target.HittableEnemies)
        {
            context.Simulator.ApplyPower<T>(
                capturedEnemies ?? context.State.HittableEnemies,
                amount,
                applier,
                cardSource: null);
            return;
        }

        var creature = target == Target.Owner ? context.Potion.Owner.Creature : context.Target;
        if (creature is not null)
        {
            context.Simulator.ApplyPower<T>(creature, amount, applier, cardSource: null);
        }
    }

    private enum Target
    {
        Owner,
        Selected,
        HittableEnemies
    }

    private sealed class Captures(int amountSlots, int groupSlots)
    {
        public decimal[] Amounts { get; } = amountSlots == 0 ? [] : new decimal[amountSlots];

        public IReadOnlyList<Creature>[] Groups { get; } =
            groupSlots == 0 ? [] : new IReadOnlyList<Creature>[groupSlots];
    }
}
