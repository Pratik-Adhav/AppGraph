namespace AppGraph.Core.Code;

/// <summary>A declaration's span in a source file.</summary>
/// <param name="Path">File path relative to the solution directory, '/'-separated.</param>
/// <param name="StartLine">1-based first line of the declaration (including attributes).</param>
/// <param name="EndLine">1-based last line of the declaration.</param>
public sealed record SourceLocation(string Path, int StartLine, int EndLine);
