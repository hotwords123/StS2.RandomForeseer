using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Animation;
using MegaCrit.Sts2.Core.Bindings.MegaSpine;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using RandomForeseer.ObjectGraph.Copiers;
using RandomForeseer.ObjectGraph.Metadata;
using RandomForeseer.Utils;
using STS2RitsuLib.Scaffolding.Visuals.StateMachine;

namespace RandomForeseer.ObjectGraph.Policies;

/// <summary>Common game model, event, immutable and collection rules.</summary>
internal static class CommonGraphRules
{
    public static GraphReferenceRule RejectOpaqueReference { get; } =
        new("reference.opaque", GraphTypeTraits.IsOpaque, GraphReferenceStrategy.Reject);

    public static GraphValueRule RejectOpaqueValue { get; } =
        new("value.opaque", GraphTypeTraits.IsOpaque, GraphValueAction.Reject);

    public static GraphReferenceRule ShareImmutableReference { get; } =
        new("reference.immutable", GraphTypeTraits.IsImmutable, GraphReferenceStrategy.Share);

    public static GraphValueRule KeepImmutableValue { get; } =
        new("value.immutable", GraphTypeTraits.IsImmutable, GraphValueAction.Keep);

    public static GraphReferenceRule Box { get; } =
        new("reference.box", type => type.IsValueType, GraphReferenceStrategy.Clone);

    /// <summary>Share canonical instances and clone mutable ones.</summary>
    public static GraphReferenceRule Models { get; } = new(
        "reference.model",
        type => typeof(AbstractModel).IsAssignableFrom(type),
        GraphReferenceStrategy.Choose(selection => selection.GetSource<AbstractModel>().IsMutable
            ? GraphReferenceAction.Clone
            : GraphReferenceAction.Share));

    /// <summary>Omits event subscribers under the current visual-only capture assumption.</summary>
    public static GraphFieldRule ResetEvent { get; } = new(
        "field.event",
        field =>
            typeof(Delegate).IsAssignableFrom(field.FieldType) &&
            field.DeclaringType!.GetEvent(field.Name, ReflectionFlags.AllInstance | BindingFlags.DeclaredOnly) != null,
        GraphFieldAction.Reset);

    /// <summary>
    /// Treat disposable references on models as transient handles. Leave Godot fields to the
    /// reference policy so snapshots can share visual resources by runtime type.
    /// </summary>
    public static GraphFieldRule ResetModelDisposable { get; } = new(
        "field.model_disposable",
        field =>
            typeof(AbstractModel).IsAssignableFrom(field.DeclaringType) &&
            !field.FieldType.IsValueType &&
            typeof(IDisposable).IsAssignableFrom(field.FieldType) &&
            !typeof(Godot.GodotObject).IsAssignableFrom(field.FieldType),
        GraphFieldAction.Reset);

    /// <summary>Prediction never resumes live async work, so detach tokens from their cancellation sources.</summary>
    public static GraphFieldRule ResetCancellationToken { get; } = new(
        "field.cancellation_token",
        field => field.FieldType == typeof(CancellationToken),
        GraphFieldAction.Reset);

    /// <summary>Resolves target sharing against the active copier's policy and context.</summary>
    public static GraphReferenceRule Delegate { get; } = new(
        "reference.delegate",
        type => typeof(Delegate).IsAssignableFrom(type),
        GraphDelegateCopier.Strategy);

    public static GraphReferenceRule Array { get; } = new(
        "collection.array",
        type => type.IsArray ? GraphReferenceStrategy.CloneWith(GraphArrayCopier.Create(type)) : null);

    public static GraphReferenceRule List { get; } = new(
        "collection.list",
        type => GenericGraphCopier.Match(type, typeof(List<>), typeof(GraphListCopier<>)));

    public static GraphReferenceRule Dictionary { get; } = new(
        "collection.dictionary",
        type => GenericGraphCopier.Match(type, typeof(Dictionary<,>), typeof(GraphDictionaryCopier<,>)));

    public static GraphReferenceRule HashSet { get; } = new(
        "collection.hashset",
        type => GenericGraphCopier.Match(type, typeof(HashSet<>), typeof(GraphHashSetCopier<>)));

    public static GraphReferenceRule ConditionalWeakTable { get; } = new(
        "collection.conditional_weak_table",
        type => GenericGraphCopier.Match(
            type,
            typeof(ConditionalWeakTable<,>),
            typeof(GraphConditionalWeakTableCopier<,>)));

    public static GraphReferenceRule WeakReferences { get; } = new(
        "reference.weak",
        type => type == typeof(WeakReference)
            ? GraphReferenceStrategy.CloneWith(GraphWeakReferenceCopier.Instance)
            : GenericGraphCopier.Match(type, typeof(WeakReference<>), typeof(GraphWeakReferenceCopier<>)));

    public static GraphReferenceRule AsyncLocal { get; } = new(
        "reference.async_local",
        type => GenericGraphCopier.Match(type, typeof(AsyncLocal<>), typeof(GraphAsyncLocalCopier<>)));

    public static IReadOnlyList<GraphReferenceRule> References { get; } =
    [
        ShareImmutableReference,
        Box,
        Delegate, ConditionalWeakTable, WeakReferences, AsyncLocal,
        Array, List, Dictionary, HashSet,
        RejectOpaqueReference
    ];

    public static IReadOnlyList<GraphValueRule> Values { get; } =
    [
        KeepImmutableValue, RejectOpaqueValue
    ];

    public static IReadOnlyList<GraphFieldRule> Fields { get; } =
    [
        ResetEvent, ResetModelDisposable, ResetCancellationToken
    ];

    /// <summary>Share visual resources in snapshots. Match these before excluding other Godot objects.</summary>
    public static GraphReferenceRule ShareVisualResource { get; } =
        new("reference.visual_resource", IsVisualResource, GraphReferenceStrategy.Share);

    /// <summary>Omit Godot objects without traversing or disposing them.</summary>
    public static GraphReferenceRule ExcludeGodotObject { get; } =
        new("reference.godot_object", typeof(Godot.GodotObject).IsAssignableFrom, GraphReferenceStrategy.Exclude);

    /// <summary>Omit animation controllers and native Spine bindings before reaching playback callbacks.</summary>
    public static GraphReferenceRule ExcludeAnimationState { get; } = new(
        "reference.animation_state",
        type =>
            typeof(MegaSpineBinding).IsAssignableFrom(type) ||
            typeof(CreatureAnimator).IsAssignableFrom(type) ||
            type == typeof(ModAnimStateMachine),
        GraphReferenceStrategy.Exclude);

    /// <summary>Omit live commands, choice contexts, asynchronous work and locks.</summary>
    public static GraphReferenceRule ExcludeExecutionState { get; } = new(
        "reference.execution_state",
        type => IsGameExecutionContext(type) || IsRuntimeExecutionState(type),
        GraphReferenceStrategy.Exclude);

    private static bool IsGameExecutionContext(Type type) =>
        typeof(AttackCommand).IsAssignableFrom(type) ||
        typeof(AttackContext).IsAssignableFrom(type) ||
        typeof(PlayerChoiceContext).IsAssignableFrom(type) ||
        typeof(GameAction).IsAssignableFrom(type);

    private static bool IsRuntimeExecutionState(Type type) =>
        typeof(Task).IsAssignableFrom(type) ||
        typeof(TaskCompletionSource).IsAssignableFrom(type) ||
        GraphTypeTraits.IsOrDerivesFromGeneric(type, typeof(TaskCompletionSource<>)) ||
        typeof(CancellationTokenSource).IsAssignableFrom(type) ||
        typeof(SemaphoreSlim).IsAssignableFrom(type) ||
        type == typeof(Lock);

    private static bool IsVisualResource(Type type) =>
        typeof(Godot.Texture).IsAssignableFrom(type) ||
        typeof(Godot.Material).IsAssignableFrom(type) ||
        typeof(Godot.Shader).IsAssignableFrom(type) ||
        typeof(Godot.Font).IsAssignableFrom(type);
}
