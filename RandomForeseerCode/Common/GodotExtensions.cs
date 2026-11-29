using Godot;

namespace RandomForeseer.Common;

internal static class GodotExtensions
{
    public static IEnumerable<Control> Descendants(this Control parent)
    {
        foreach (var child in parent.GetChildren().OfType<Control>())
        {
            yield return child;

            foreach (var descendant in child.Descendants())
            {
                yield return descendant;
            }
        }
    }
}
