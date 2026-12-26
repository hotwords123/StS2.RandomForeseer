namespace RandomForeseer.Utils;

internal static class NamespaceUtils
{
    /// <summary>Matches the parent namespace itself and its descendants.</summary>
    public static bool IsWithin(string? ns, string parent) =>
        ns != null &&
        ns.StartsWith(parent, StringComparison.Ordinal) &&
        (ns.Length == parent.Length || ns[parent.Length] == '.');
}
