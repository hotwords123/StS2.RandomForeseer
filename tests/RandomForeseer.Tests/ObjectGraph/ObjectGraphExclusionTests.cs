using System.Runtime.CompilerServices;
using RandomForeseer.ObjectGraph;
using RandomForeseer.ObjectGraph.Policies;
using RandomForeseer.Tests.ObjectGraph.Infrastructure;
using Xunit.Sdk;

namespace RandomForeseer.Tests.ObjectGraph;

/// <summary>
/// Verifies how <see cref="PredictionGraphCopier"/> handles <see cref="GraphReferenceAction.Exclude"/>
/// at required references, positional slots, keyed entries and weak targets. Checks that
/// <see cref="ObjectGraphAssert"/> and <see cref="GraphSourceSnapshot"/> still detect incorrect retention and source writes.
/// </summary>
public sealed class ObjectGraphExclusionTests
{
    private readonly GraphCopyPolicy _policy = new(
        referenceRules:
        [
            new(
                "test.node",
                type => type == typeof(Node),
                GraphReferenceStrategy.Choose(selection => selection.GetSource<Node>().Excluded
                    ? GraphReferenceAction.Exclude
                    : GraphReferenceAction.Clone))
        ],
        valueFallback: GraphValueAction.Fields);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExcludedRootOrDelegateTargetFailsCapture(bool delegateTarget)
    {
        var excluded = new Node { Excluded = true };
        object source = delegateTarget ? (Func<Node?>)excluded.Read : excluded;
        using var scope = new PredictionObjectScope();
        var copier = new PredictionGraphCopier(scope, _policy);

        Assert.Throws<NotSupportedException>(() => copier.Copy(source));
        Assert.Throws<ObjectDisposedException>(() => copier.Copy(new Node()));
    }

    [Fact]
    public void FieldsAndSequencesClearOnlyTheExcludedSlot()
    {
        var excluded = new Node { Excluded = true };
        var kept = new Node { Next = excluded };
        Node?[] elements = [excluded, kept];
        List<Node?> items = [kept, excluded, kept];
        using var scope = new PredictionObjectScope();
        var copier = new PredictionGraphCopier(scope, _policy);

        var array = copier.Copy(elements);
        var list = copier.Copy(items);

        Assert.Null(array[0]);
        var copy = Assert.IsType<Node>(array[1]);
        Assert.Null(copy.Next);
        Assert.Equal(new Node?[] { copy, null, copy }, list);
        Assert.Same(excluded, kept.Next);
        ObjectGraphAssert.Equivalent(elements, array, scope, _policy);
        ObjectGraphAssert.Equivalent(items, list, scope, _policy);

        copy.Next = excluded;
        Assert.ThrowsAny<XunitException>(() => ObjectGraphAssert.Equivalent(elements, array, scope, _policy));
    }

    [Fact]
    public void KeyedCollectionsSkipExcludedEntriesButKeepNulls()
    {
        var excluded = new Node { Excluded = true };
        var kept = new Node();
        var dictionary = new Dictionary<object, object?>
        {
            [excluded] = Task.CompletedTask, // Rejected if the value is visited after excluding the key.
            ["excluded-value"] = excluded,
            [kept] = null
        };
        var set = new HashSet<object?> { excluded, kept, null };
        var before = GraphSourceSnapshot.Capture(dictionary, _policy);
        using var scope = new PredictionObjectScope();
        var copier = new PredictionGraphCopier(scope, _policy);

        var copied = copier.Copy(dictionary);
        var copiedSet = copier.Copy(set);

        var pair = Assert.Single(copied);
        Assert.Same(scope.GetClone(kept), pair.Key);
        Assert.Null(pair.Value);
        Assert.True(copiedSet.SetEquals([pair.Key, null]));
        ObjectGraphAssert.Equivalent(dictionary, copied, scope, _policy);
        ObjectGraphAssert.Equivalent(set, copiedSet, scope, _policy);
        before.AssertUnchanged();

        copied["excluded-value"] = null;
        Assert.ThrowsAny<XunitException>(() => ObjectGraphAssert.Equivalent(dictionary, copied, scope, _policy));
        dictionary[excluded] = null;
        Assert.ThrowsAny<XunitException>(before.AssertUnchanged);
    }

    [Fact]
    public void ExclusionInsideATupleKeyClearsOnlyTheMember()
    {
        var excluded = new Node { Excluded = true };
        var kept = new Node();
        var source = new Dictionary<(int, Node?), string>
        {
            [(1, excluded)] = "cleared",
            [(1, kept)] = "mapped"
        };
        using var scope = new PredictionObjectScope();
        var copy = new PredictionGraphCopier(scope, _policy).Copy(source);

        Assert.Equal("cleared", copy[(1, null)]);
        Assert.Equal("mapped", copy[(1, scope.GetClone(kept))]);
        ObjectGraphAssert.Equivalent(source, copy, scope, _policy);
    }

    [Fact]
    public void WeakEdgesDropExcludedTargetsAndTableEntries()
    {
        var excluded = new Node { Excluded = true };
        var key = new Node();
        var table = new ConditionalWeakTable<Node, object>();
        table.Add(excluded, Task.CompletedTask);
        table.Add(key, excluded);
        using var scope = new PredictionObjectScope();
        var copier = new PredictionGraphCopier(scope, _policy);

        Assert.Empty(copier.Copy(table));
        Assert.Null(copier.Copy(new WeakReference(excluded)).Target);
        Assert.False(copier.Copy(new WeakReference<Node>(excluded)).TryGetTarget(out _));
        Assert.True(table.TryGetValue(key, out var original));
        Assert.Same(excluded, original);
    }

    private sealed class Node
    {
        public bool Excluded;
        public Node? Next;

        public Node? Read() => Next;
    }
}
