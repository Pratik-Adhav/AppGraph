using AppGraph.Core.Code;

namespace AppGraph.Core.Diagnostics;

/// <summary>
/// A problem or notable fact found while loading or analyzing input.
/// Failures are never swallowed: they become diagnostics included in the output.
/// </summary>
/// <param name="Code">Stable identifier, e.g. <c>DISC011</c>. See <see cref="DiagnosticCodes"/>.</param>
/// <param name="ProjectId">The project this diagnostic is about, when attributable; null for solution-level.</param>
/// <param name="Location">Source location, when the diagnostic is about a specific piece of code.</param>
public sealed record AnalysisDiagnostic(
    DiagnosticSeverity Severity,
    string Code,
    DiagnosticSource Source,
    string Message,
    string? ProjectId = null,
    SourceLocation? Location = null);
