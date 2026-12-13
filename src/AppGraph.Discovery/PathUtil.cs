namespace AppGraph.Discovery;

/// <summary>Path normalization used for stable IDs and path comparisons.</summary>
public static class PathUtil
{
    /// <summary>
    /// Windows and macOS default to case-insensitive file systems; Linux is case-sensitive.
    /// (A case-sensitive APFS volume on macOS is possible but rare; not handled in V1.)
    /// </summary>
    public static bool CaseInsensitiveFileSystem { get; } = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS();

    public static StringComparison Comparison { get; } =
        CaseInsensitiveFileSystem ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    public static StringComparer Comparer { get; } =
        CaseInsensitiveFileSystem ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

    private static readonly EnumerationOptions ExactNameLookup = new()
    {
        MatchCasing = MatchCasing.CaseInsensitive,
        MatchType = MatchType.Simple,
        AttributesToSkip = 0,
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
    };

    /// <summary>
    /// Full path with ".." resolved and, on case-insensitive file systems, every existing segment rewritten to
    /// its on-disk casing. This makes IDs independent of how a .sln or ProjectReference happened to spell a path.
    /// Segments that do not exist are kept as written.
    /// </summary>
    public static string Canonicalize(string path)
    {
        var full = Path.GetFullPath(path);
        if (!CaseInsensitiveFileSystem)
            return full;

        var root = Path.GetPathRoot(full)!;
        var current = OperatingSystem.IsWindows() ? root.ToUpperInvariant() : root;
        var segments = full[root.Length..].Split(
            [Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries);

        foreach (var segment in segments)
        {
            current = Path.Combine(current, OnDiskName(current, segment));
        }

        return current;
    }

    private static string OnDiskName(string directory, string segment)
    {
        if (segment.IndexOfAny(['*', '?']) >= 0 || !Directory.Exists(directory))
            return segment;

        string? caseInsensitiveMatch = null;
        foreach (var entry in Directory.EnumerateFileSystemEntries(directory, segment, ExactNameLookup))
        {
            var name = Path.GetFileName(entry);
            if (string.Equals(name, segment, StringComparison.Ordinal))
                return name;
            if (caseInsensitiveMatch is null && string.Equals(name, segment, StringComparison.OrdinalIgnoreCase))
                caseInsensitiveMatch = name;
        }

        return caseInsensitiveMatch ?? segment;
    }

    /// <summary>
    /// MSBuild path values conventionally use '\\'. MSBuild fixes separators in item includes on Unix, but not in
    /// property values, so any path read from a property must go through this before being used on disk.
    /// </summary>
    public static string FromMSBuild(string value)
        => OperatingSystem.IsWindows() ? value : value.Replace('\\', '/');

    /// <summary>Stable ID: path relative to <paramref name="solutionDirectory"/>, always '/'-separated.</summary>
    public static string ToId(string solutionDirectory, string canonicalPath)
        => Path.GetRelativePath(solutionDirectory, canonicalPath).Replace('\\', '/');

    public static bool IsUnder(string path, string directory)
    {
        var dir = Path.EndsInDirectorySeparator(directory) ? directory : directory + Path.DirectorySeparatorChar;
        return path.StartsWith(dir, Comparison);
    }
}
