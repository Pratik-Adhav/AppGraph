namespace SampleShop.Shared;

// Mutual recursion (Normalize <-> Collapse): the call graph contains a cycle.
public static class TextNormalizer
{
    public static string Normalize(string text)
        => text.Contains("  ", StringComparison.Ordinal) ? Collapse(text) : text.Trim();

    private static string Collapse(string text)
        => Normalize(text.Replace("  ", " ", StringComparison.Ordinal));
}
