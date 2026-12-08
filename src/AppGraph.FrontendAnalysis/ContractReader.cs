using System.Text.Json;
using System.Text.Json.Serialization;
using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;

namespace AppGraph.FrontendAnalysis;

/// <summary>Validates and maps the tool's JSON (contract version <see cref="FrontendAnalyzer.ContractVersion"/>).</summary>
internal static class ContractReader
{
    // Enums are written by the tool as their names ("Class", "Component", "High", ...).
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter(allowIntegerValues: false) } };

    // Contract shape (tools/appgraph-ts/src/cli.mjs + discover.mjs).
    private sealed record Output(int ContractVersion, ToolDto? Tool, string? Command, ResultDto? Result, List<DiagnosticDto>? Diagnostics);
    private sealed record ToolDto(string Name, string Version, string TypeScript);
    private sealed record ResultDto(string? Framework, int? WorkspaceVersion, VersionsDto? Versions, List<ProjectDto>? Projects,
        List<FrontendFile>? Files, List<FrontendSymbol>? Symbols,
        List<FrontendInjection>? Injections, List<FrontendCall>? Calls, List<ClientRoute>? Routes, List<FrontendNavigation>? Navigations, List<FrontendBootstrap>? Bootstrap,
        List<FrontendTemplate>? Templates, List<TemplateUsage>? TemplateUsages, List<TemplateCall>? TemplateCalls, List<TemplatePipe>? TemplatePipes,
        List<FrontendHttpCall>? HttpCalls, List<FrontendUrlRewrite>? UrlRewrites);
    private sealed record VersionsDto(string? AngularDeclared, string? AngularInstalled, string? TypeScriptDeclared, string? TypeScriptInstalled, bool DependenciesInstalled);
    private sealed record ProjectDto(
        string Name, string? ProjectType, string? Root, string? SourceRoot, string? Prefix, string? Builder, string? TsConfig, string? Entry,
        List<ReplacementDto>? FileReplacements, List<ConfigurationDto>? Configurations, string? DefaultConfiguration, List<string>? SourceFiles);
    private sealed record ConfigurationDto(string Name, List<ReplacementDto>? FileReplacements);
    private sealed record ReplacementDto(string Replace, string With);
    private sealed record DiagnosticDto(string Severity, string Code, string Message, string? Project, LocationDto? Location);
    private sealed record LocationDto(string Path, int StartLine, int EndLine);

    public static FrontendInventory Empty(string workspace, string workspaceId, List<AnalysisDiagnostic> diagnostics)
        => new(workspace, workspaceId, "Angular", null, new FrontendVersions(null, null, null, null, false), [], [], [], [], [], [], [], [], [], [], [], [], [], [], null, diagnostics);

    public static FrontendInventory Read(string json, string workspace, string workspaceId, List<AnalysisDiagnostic> diagnostics)
    {
        void Invalid(string why) => diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Error, DiagnosticCodes.FrontendContractInvalid, DiagnosticSource.Frontend,
            $"The frontend analyzer's output is not usable ({why}); the frontend is not analyzed."));

        Output? output;
        try
        {
            output = JsonSerializer.Deserialize<Output>(json, Json);
        }
        catch (JsonException e)
        {
            Invalid($"invalid JSON: {e.Message}");
            return Empty(workspace, workspaceId, diagnostics);
        }
        if (output is null || output.ContractVersion != FrontendAnalyzer.ContractVersion)
        {
            Invalid($"contract version {output?.ContractVersion.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "missing"}, expected {FrontendAnalyzer.ContractVersion}");
            return Empty(workspace, workspaceId, diagnostics);
        }
        if (output.Result is null || output.Tool is null || output.Command != "analyze")
        {
            Invalid("result, tool or command missing");
            return Empty(workspace, workspaceId, diagnostics);
        }
        if (Incomplete(output.Result) is { } missing)
        {
            Invalid(missing);
            return Empty(workspace, workspaceId, diagnostics);
        }

        foreach (var d in output.Diagnostics ?? [])
        {
            // An unknown severity is a contract problem, but the diagnostic itself is kept (as an Error), never dropped.
            var message = d.Message;
            if (!Enum.TryParse<DiagnosticSeverity>(d.Severity, ignoreCase: false, out var severity))
            {
                severity = DiagnosticSeverity.Error;
                message = $"(unknown severity '{d.Severity}' reported as Error) {d.Message}";
            }
            // TypeScript's own tsconfig/program diagnostics carry their TSnnnn code in the message.
            var source = d.Code is DiagnosticCodes.TsConfigUnreadable or DiagnosticCodes.TsConfigInvalid or DiagnosticCodes.TypeScriptSyntaxError or DiagnosticCodes.WorkspaceJsonInvalid
                ? DiagnosticSource.TypeScriptCompiler
                : DiagnosticSource.Frontend;
            diagnostics.Add(new AnalysisDiagnostic(severity, d.Code, source, message, d.Project,
                d.Location is { } l ? new SourceLocation(l.Path, l.StartLine, l.EndLine) : null));
        }

        var r = output.Result;
        var v = r.Versions ?? new VersionsDto(null, null, null, null, false);
        static IReadOnlyList<FileReplacement> Replacements(List<ReplacementDto>? list) => (list ?? []).Select(x => new FileReplacement(x.Replace, x.With)).ToList();
        var projects = (r.Projects ?? []).Select(p => new FrontendProject(
            p.Name, p.ProjectType, p.Root ?? "", p.SourceRoot, p.Prefix, p.Builder, p.TsConfig, p.Entry,
            Replacements(p.FileReplacements),
            (p.Configurations ?? []).Select(c => new BuildConfiguration(c.Name, Replacements(c.FileReplacements))).ToList(),
            p.DefaultConfiguration,
            p.SourceFiles ?? [])).ToList();

        return new FrontendInventory(workspace, workspaceId, r.Framework ?? "Angular", r.WorkspaceVersion,
            new FrontendVersions(v.AngularDeclared, v.AngularInstalled, v.TypeScriptDeclared, v.TypeScriptInstalled, v.DependenciesInstalled),
            projects, r.Files!, r.Symbols!, r.Injections!, r.Calls!, r.Routes!, r.Navigations!, r.Bootstrap!,
            r.Templates!, r.TemplateUsages!, r.TemplateCalls!, r.TemplatePipes!, r.HttpCalls!, r.UrlRewrites!, new FrontendTool(output.Tool.Name, output.Tool.Version, output.Tool.TypeScript, output.ContractVersion), diagnostics);
    }

    /// <summary>
    /// Files and symbols are deserialized straight into Core records, so required values the tool failed to write would
    /// otherwise surface later as nulls. Returns what is missing, or null.
    /// </summary>
    private static string? Incomplete(ResultDto r)
    {
        if (r.Files is null || r.Symbols is null)
            return "files or symbols missing";
        foreach (var f in r.Files)
        {
            if (f?.Path is null || f.Projects is null)
                return "a file without path or projects";
        }
        foreach (var s in r.Symbols)
        {
            if (s?.Id is null || s.Name is null || s.File is null || s.Location is null || s.Extends is null || s.Implements is null || s.Members is null)
                return $"symbol '{s?.Id ?? "?"}' is incomplete";
            if (s.Members.Any(m => m?.Id is null || m.Name is null || m.Decorators is null || m.Parameters is null || m.Parameters.Any(p => p?.Name is null)))
                return $"a member of symbol '{s.Id}' is incomplete";
            if (s.Angular is { } a && (a.StyleUrls is null || a.Imports is null || a.Providers is null || a.Declarations is null || a.Exports is null || a.Bootstrap is null
                                       || new[] { a.Imports, a.Providers, a.Declarations, a.Exports, a.Bootstrap }.Any(list => list.Any(x => x?.Name is null))))
                return $"the Angular metadata of symbol '{s.Id}' is incomplete";
        }
        if (r.Injections is null || r.Calls is null || r.Routes is null || r.Navigations is null || r.Bootstrap is null)
            return "injections, calls, routes, navigations or bootstrap missing";
        if (r.Injections.Any(i => i?.Symbol is null || i.Token?.Name is null || i.Flags is null))
            return "an injection is incomplete";
        if (r.Calls.Any(c => c?.From is null || c.Target?.Name is null || c.Lines is null))
            return "a call is incomplete";
        if (r.Routes.Any(x => x?.Id is null || x.DefinedIn is null || x.PathMatch is null || x.Guards is null || x.Resolvers is null
                              || x.Guards.Any(g => g?.Ref?.Name is null) || x.Resolvers.Any(v => v?.Ref?.Name is null)))
            return "a route is incomplete";
        if (r.Navigations.Any(n => n?.From is null || n.Method is null))
            return "a navigation is incomplete";
        if (r.Bootstrap.Any(b => b?.File is null || b.Root?.Name is null))
            return "a bootstrap entry is incomplete";
        if (r.Templates is null || r.TemplateUsages is null || r.TemplateCalls is null || r.TemplatePipes is null)
            return "templates, template usages, template calls or template pipes missing";
        if (r.Templates.Any(t => t?.Component is null || t.Path is null))
            return "a template is incomplete";
        if (r.TemplateUsages.Any(u => u?.Component is null || u.Target?.Name is null || u.Element is null || u.Inputs is null || u.Outputs is null || u.Lines is null
                                      || u.Inputs.Any(i => i?.Name is null)))
            return "a template usage is incomplete";
        if (r.TemplateCalls.Any(c => c?.Component is null || c.Name is null || c.Trigger is null || c.Lines is null))
            return "a template call is incomplete";
        if (r.TemplatePipes.Any(p => p?.Component is null || p.Name is null || p.Lines is null))
            return "a template pipe is incomplete";
        if (r.HttpCalls is null || r.UrlRewrites is null)
            return "httpCalls or urlRewrites missing";
        if (r.HttpCalls.Any(c => c?.From is null || c.Urls is null || c.Urls.Any(u => u?.Project is null || u.Pattern is null || u.Parts is null || u.Parts.Any(p => p?.Text is null))))
            return "an HTTP call is incomplete";
        return null;
    }
}
