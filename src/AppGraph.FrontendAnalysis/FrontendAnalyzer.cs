using System.ComponentModel;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;

namespace AppGraph.FrontendAnalysis;

/// <summary>
/// Layer 7: analyzes an Angular workspace by running <c>tools/appgraph-ts analyze</c> (7a discovery, 7b symbols, 7c relationships, 7d templates, 7e HTTP calls). Never throws for analysis
/// problems: a missing Node, an uninstalled tool, a tool crash or an unexpected contract each become an FE0xx diagnostic
/// on an (empty) inventory, so a scan always states what was not analyzed.
/// </summary>
public static class FrontendAnalyzer
{
    public const int ContractVersion = 5;
    public const int MinimumNodeMajor = 18;

    private const string ToolRelativePath = "tools/appgraph-ts";

    public static async Task<FrontendInventory> AnalyzeAsync(string workspacePath, FrontendToolOptions? options = null, CancellationToken cancellationToken = default)
    {
        options ??= new FrontendToolOptions();
        var workspace = Path.GetFullPath(workspacePath);
        var workspaceId = new DirectoryInfo(workspace).Name;
        var diagnostics = new List<AnalysisDiagnostic>();
        FrontendInventory Empty() => ContractReader.Empty(workspace, workspaceId, diagnostics);
        void Fail(string code, string message) => diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, code, DiagnosticSource.Frontend, message));

        var toolDirectory = options.ToolDirectory ?? FindToolDirectory();
        if (toolDirectory is null || !File.Exists(Path.Combine(toolDirectory, "src", "cli.mjs")))
        {
            Fail(DiagnosticCodes.FrontendToolNotInstalled, $"The frontend analyzer ({ToolRelativePath}) was not found; the frontend is not analyzed.");
            return Empty();
        }
        if (!File.Exists(Path.Combine(toolDirectory, "node_modules", "typescript", "package.json")))
        {
            Fail(DiagnosticCodes.FrontendToolNotInstalled, $"The frontend analyzer's dependencies are not installed: run 'npm ci' in {ToolRelativePath}. The frontend is not analyzed.");
            return Empty();
        }

        // Node must exist and be recent enough for the tool (ES modules, fs APIs).
        ProcessResult version;
        try
        {
            version = await NodeProcess.RunAsync(options.NodePath, ["--version"], toolDirectory, TimeSpan.FromSeconds(30), cancellationToken);
        }
        catch (Win32Exception)
        {
            Fail(DiagnosticCodes.NodeUnavailable, $"Node.js was not found ('{options.NodePath}'). Install Node {MinimumNodeMajor}+; the frontend is not analyzed.");
            return Empty();
        }
        var major = ParseNodeMajor(version.Stdout);
        if (version.ExitCode != 0 || major is null || major < MinimumNodeMajor)
        {
            Fail(DiagnosticCodes.NodeUnavailable, $"Node.js {MinimumNodeMajor}+ is required; '{options.NodePath} --version' printed '{version.Stdout.Trim()}'. The frontend is not analyzed.");
            return Empty();
        }

        var run = await NodeProcess.RunAsync(options.NodePath, [Path.Combine(toolDirectory, "src", "cli.mjs"), "analyze", workspace],
            toolDirectory, options.EffectiveTimeout, cancellationToken);
        if (run.TimedOut)
        {
            Fail(DiagnosticCodes.FrontendToolFailed, $"The frontend analyzer did not finish within {options.EffectiveTimeout.TotalMinutes:0} minutes.");
            return Empty();
        }
        if (run.ExitCode != 0)
        {
            var stderr = string.Join(" | ", run.Stderr.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Take(10));
            Fail(DiagnosticCodes.FrontendToolFailed, $"The frontend analyzer failed (exit code {run.ExitCode}): {stderr}");
            return Empty();
        }

        return ContractReader.Read(run.Stdout, workspace, workspaceId, diagnostics);
    }

    public static int? ParseNodeMajor(string versionOutput)
    {
        var text = versionOutput.Trim().TrimStart('v');
        var dot = text.IndexOf('.');
        return int.TryParse(dot < 0 ? text : text[..dot], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var major) ? major : null;
    }

    /// <summary>tools/appgraph-ts above the application directory or the current directory (repository layout).</summary>
    public static string? FindToolDirectory()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
            {
                var candidate = Path.Combine(dir.FullName, "tools", "appgraph-ts");
                if (File.Exists(Path.Combine(candidate, "package.json")))
                    return candidate;
            }
        }
        return null;
    }
}
