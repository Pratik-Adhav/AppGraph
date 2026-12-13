using AppGraph.Core.Diagnostics;

namespace AppGraph.Core.Frontend;

/// <summary>
/// Layer 7: an Angular CLI workspace as analyzed by tools/appgraph-ts (7a discovery, 7b symbols, 7c relationships, 7d templates, 7e HTTP calls). Plain data only: no Node or TypeScript types
/// (CLAUDE.md). All paths except <see cref="WorkspacePath"/> are relative to the workspace root, with '/' separators.
/// </summary>
/// <param name="WorkspacePath">Absolute path of the workspace directory (the one containing angular.json).</param>
/// <param name="WorkspaceId">Stable workspace identifier: the workspace directory name.</param>
/// <param name="Framework">Frontend framework; "Angular" for now (the model is kept framework-neutral).</param>
/// <param name="WorkspaceVersion">angular.json "version" (1 for every Angular CLI v6+ workspace).</param>
/// <param name="Files">Every compiled TypeScript file of the workspace, ordinal order.</param>
/// <param name="Symbols">Top-level declarations of those files, by file then position.</param>
/// <param name="Injections">What Angular DI provides to each class or function (7c).</param>
/// <param name="Calls">Calls and instantiations, resolved by the type checker (7c).</param>
/// <param name="Routes">Router configuration in configuration order, depth first (7c).</param>
/// <param name="Navigations">Navigations matched to routes: router.navigate / navigateByUrl (7c) and template routerLinks (7d).</param>
/// <param name="Bootstrap">How the application starts (7c).</param>
/// <param name="Templates">Component templates (7d).</param>
/// <param name="TemplateUsages">Components and directives used in templates (7d).</param>
/// <param name="TemplateCalls">Component members called from templates (7d).</param>
/// <param name="TemplatePipes">Pipes used in templates (7d).</param>
/// <param name="HttpCalls">HttpClient and fetch calls with their URLs per build configuration (7e).</param>
/// <param name="UrlRewrites">Interceptors rewriting request URLs (7e).</param>
/// <param name="Tool">The analyzer that produced this inventory; null when it could not run.</param>
public sealed record FrontendInventory(
    string WorkspacePath,
    string WorkspaceId,
    string Framework,
    int? WorkspaceVersion,
    FrontendVersions Versions,
    IReadOnlyList<FrontendProject> Projects,
    IReadOnlyList<FrontendFile> Files,
    IReadOnlyList<FrontendSymbol> Symbols,
    IReadOnlyList<FrontendInjection> Injections,
    IReadOnlyList<FrontendCall> Calls,
    IReadOnlyList<ClientRoute> Routes,
    IReadOnlyList<FrontendNavigation> Navigations,
    IReadOnlyList<FrontendBootstrap> Bootstrap,
    IReadOnlyList<FrontendTemplate> Templates,
    IReadOnlyList<TemplateUsage> TemplateUsages,
    IReadOnlyList<TemplateCall> TemplateCalls,
    IReadOnlyList<TemplatePipe> TemplatePipes,
    IReadOnlyList<FrontendHttpCall> HttpCalls,
    IReadOnlyList<FrontendUrlRewrite> UrlRewrites,
    FrontendTool? Tool,
    IReadOnlyList<AnalysisDiagnostic> Diagnostics);

/// <param name="AngularDeclared">Version range of @angular/core in package.json, e.g. <c>^21.0.0</c>.</param>
/// <param name="AngularInstalled">Version of @angular/core actually installed in node_modules.</param>
/// <param name="DependenciesInstalled">Whether node_modules provides @angular/core (needed for type information).</param>
public sealed record FrontendVersions(
    string? AngularDeclared,
    string? AngularInstalled,
    string? TypeScriptDeclared,
    string? TypeScriptInstalled,
    bool DependenciesInstalled);

/// <param name="ContractVersion">Version of the JSON contract between the tool and AppGraph.</param>
/// <param name="TypeScript">TypeScript version the analysis ran with (pinned in tools/appgraph-ts).</param>
public sealed record FrontendTool(string Name, string Version, string TypeScript, int ContractVersion);

/// <summary>One project of angular.json (an application or a library).</summary>
/// <param name="Name">Project name in angular.json; unique within the workspace.</param>
/// <param name="ProjectType">"application", "library", or null when angular.json does not say.</param>
/// <param name="Builder">Build target builder, e.g. <c>@angular/build:application</c>.</param>
/// <param name="TsConfig">tsconfig of the build target (the one that decides which files are compiled).</param>
/// <param name="Entry">Entry point (<c>browser</c> or <c>main</c> option), e.g. <c>src/main.ts</c>.</param>
/// <param name="FileReplacements">Replacements applied to every configuration (build options level).</param>
/// <param name="Configurations">Build configurations (development, production, ...), ordinal order.</param>
/// <param name="SourceFiles">TypeScript files compiled for this project: reached from the tsconfig roots through
/// imports, inside the workspace, excluding node_modules and declaration files. Ordinal order.</param>
public sealed record FrontendProject(
    string Name,
    string? ProjectType,
    string Root,
    string? SourceRoot,
    string? Prefix,
    string? Builder,
    string? TsConfig,
    string? Entry,
    IReadOnlyList<FileReplacement> FileReplacements,
    IReadOnlyList<BuildConfiguration> Configurations,
    string? DefaultConfiguration,
    IReadOnlyList<string> SourceFiles);

/// <summary>A build configuration; its file replacements decide e.g. which environment file (and API base URL) applies.</summary>
public sealed record BuildConfiguration(string Name, IReadOnlyList<FileReplacement> FileReplacements);

/// <summary>At build time, <see cref="Replace"/> is compiled as <see cref="With"/>.</summary>
public sealed record FileReplacement(string Replace, string With);
