using AppGraph.Core.Code;

namespace AppGraph.Core.Api;

/// <summary>A conventional controller route registration.</summary>
/// <param name="Area">For MapAreaControllerRoute: the fixed area; otherwise null.</param>
public sealed record ConventionalRoute(string Name, string Pattern, string? Area, string RegisteredInId, SourceLocation Location);
