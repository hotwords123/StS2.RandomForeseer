using System.Reflection;
using RandomForeseer.ObjectGraph.Policies;

namespace RandomForeseer.ObjectGraph.Plans;

/// <summary>Describes a field write for IL generation: its metadata and bound operation.</summary>
internal sealed class GraphFieldPlan(FieldInfo field, GraphFieldAction action)
{
    public FieldInfo Field { get; } = field;

    public GraphFieldAction Action { get; } = action;
}

