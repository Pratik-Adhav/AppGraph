namespace AppGraph.Core.Diagnostics;

/// <summary>Which component produced a diagnostic.</summary>
public enum DiagnosticSource
{
    /// <summary>AppGraph's own discovery logic (solution parsing, classification, validation).</summary>
    Discovery,

    /// <summary>MSBuild project evaluation (in-process).</summary>
    MSBuildEvaluation,

    /// <summary>Roslyn MSBuildWorkspace (design-time build, out-of-process build host).</summary>
    MSBuildWorkspace,

    /// <summary>AppGraph's Roslyn-based code analysis (Layer 2).</summary>
    CodeAnalysis,

    /// <summary>The C# compiler (Roslyn compilation diagnostics).</summary>
    Compiler,

    /// <summary>SQL Server metadata analysis (Layer 3).</summary>
    Database,

    /// <summary>Frontend analysis (Layer 7): tools/appgraph-ts and the bridge that runs it.</summary>
    Frontend,

    /// <summary>The TypeScript compiler (tsconfig and program diagnostics reported through tools/appgraph-ts).</summary>
    TypeScriptCompiler,
}
