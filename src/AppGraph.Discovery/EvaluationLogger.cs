using AppGraph.Core.Diagnostics;
using Microsoft.Build.Framework;
using DiagnosticSource = AppGraph.Core.Diagnostics.DiagnosticSource;

namespace AppGraph.Discovery;

/// <summary>
/// Captures warnings and errors that MSBuild logs while reading/evaluating projects, so they become diagnostics
/// instead of disappearing. Discovery evaluates sequentially, so events go to whichever project is current.
/// </summary>
internal sealed class EvaluationLogger : ILogger
{
    private readonly List<AnalysisDiagnostic> _unattributed = [];
    private List<AnalysisDiagnostic>? _currentSink;
    private string? _currentProjectId;

    public LoggerVerbosity Verbosity { get; set; } = LoggerVerbosity.Quiet;
    public string? Parameters { get; set; }

    /// <summary>Events logged while no project was current.</summary>
    public IReadOnlyList<AnalysisDiagnostic> Unattributed => _unattributed;

    public void Initialize(IEventSource eventSource)
    {
        eventSource.WarningRaised += (_, e) =>
            Add(DiagnosticSeverity.Warning, Format(e.File, e.LineNumber, e.ColumnNumber, e.Code, e.Message));
        eventSource.ErrorRaised += (_, e) =>
            Add(DiagnosticSeverity.Error, Format(e.File, e.LineNumber, e.ColumnNumber, e.Code, e.Message));
    }

    public void Shutdown()
    {
    }

    public IDisposable BeginProject(string projectId, List<AnalysisDiagnostic> sink)
    {
        _currentProjectId = projectId;
        _currentSink = sink;
        return new Scope(this);
    }

    private void Add(DiagnosticSeverity severity, string message)
    {
        var code = severity == DiagnosticSeverity.Error ? DiagnosticCodes.EvaluationFailed : DiagnosticCodes.EvaluationWarning;
        var diagnostic = new AnalysisDiagnostic(severity, code, DiagnosticSource.MSBuildEvaluation, message, _currentProjectId);
        (_currentSink ?? _unattributed).Add(diagnostic);
    }

    internal static string Format(string? file, int line, int column, string? code, string? message)
    {
        var location = string.IsNullOrEmpty(file) ? "" : line > 0 ? $"{file}({line},{column}): " : $"{file}: ";
        var prefix = string.IsNullOrEmpty(code) ? "" : $"{code}: ";
        return $"{location}{prefix}{message}";
    }

    private sealed class Scope(EvaluationLogger owner) : IDisposable
    {
        public void Dispose()
        {
            owner._currentProjectId = null;
            owner._currentSink = null;
        }
    }
}
