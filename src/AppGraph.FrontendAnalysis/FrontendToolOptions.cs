namespace AppGraph.FrontendAnalysis;

/// <param name="NodePath">Node executable; "node" resolves through PATH.</param>
/// <param name="ToolDirectory">Directory of tools/appgraph-ts; null = search upwards from the app and the current directory.</param>
public sealed record FrontendToolOptions(string NodePath = "node", string? ToolDirectory = null, TimeSpan? Timeout = null)
{
    public TimeSpan EffectiveTimeout => Timeout ?? TimeSpan.FromMinutes(10);
}
