using System.Text.Json;
using System.Text.Json.Serialization;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Frontend;
using AppGraph.FrontendAnalysis;

namespace AppGraph.Tests.Frontend;

/// <summary>
/// Runs tools/appgraph-ts once per fixture (twice for the determinism check). Tests are skipped, visibly, when Node or
/// the tool's dependencies are missing: the skip reason is the FE001/FE002 diagnostic itself.
/// </summary>
public sealed class FrontendFixture : IAsyncLifetime
{
    public FrontendInventory SampleShopUi { get; private set; } = null!;
    public FrontendInventory SampleShopUiSecondRun { get; private set; } = null!;
    public FrontendInventory EdgeCases { get; private set; } = null!;
    public FrontendInventory EdgeCasesSecondRun { get; private set; } = null!;
    public string? SkipReason { get; private set; }

    public async Task InitializeAsync()
    {
        SampleShopUi = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopUiDir);
        var unavailable = SampleShopUi.Diagnostics.FirstOrDefault(d => d.Code is DiagnosticCodes.NodeUnavailable or DiagnosticCodes.FrontendToolNotInstalled);
        if (unavailable is not null)
        {
            SkipReason = $"{unavailable.Code}: {unavailable.Message}";
            return;
        }
        SampleShopUiSecondRun = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopUiDir);
        EdgeCases = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.FrontendEdgeCasesDir);
        EdgeCasesSecondRun = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.FrontendEdgeCasesDir);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition(Name)]
public sealed class FrontendCollection : ICollectionFixture<FrontendFixture>
{
    public const string Name = "Frontend";
}

internal static class FrontendText
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    public static string Serialize(FrontendInventory inventory) => JsonSerializer.Serialize(inventory, Json);

    public static string Diagnostic(AnalysisDiagnostic d)
        => $"{d.Severity} {d.Code} {d.Source} [{d.ProjectId}] {d.Message}{(d.Location is { } l ? $" @ {l.Path}:{l.StartLine}-{l.EndLine}" : "")}";
}

/// <summary>Stage 7a (workspace discovery) on fixtures/SampleShop/ui (a real Angular 21 app) and fixtures/FrontendEdgeCases.</summary>
[Collection(FrontendCollection.Name)]
public class FrontendDiscoveryTests(FrontendFixture fixture)
{
    private void SkipIfUnavailable() => Skip.If(fixture.SkipReason is not null, fixture.SkipReason);

    [SkippableFact]
    public void SampleShop_ui_workspace_and_versions()
    {
        SkipIfUnavailable();
        var ui = fixture.SampleShopUi;

        Assert.Equal((FixturePaths.SampleShopUiDir, "ui", "Angular", (int?)1), (ui.WorkspacePath, ui.WorkspaceId, ui.Framework, ui.WorkspaceVersion));
        Assert.Equal(new FrontendVersions("21.0.0", "21.0.0", "5.9.3", "5.9.3", DependenciesInstalled: true), ui.Versions);
        Assert.Equal(new FrontendTool("appgraph-ts", "0.5.0", "5.9.3", 5), ui.Tool);
        // RecentlyViewed's relative routerLink, which no route renders (7d); the URL-rewriting interceptor (7e).
        Assert.Equal(["FE134", "FE152"], ui.Diagnostics.Select(d => d.Code));
    }

    [SkippableFact]
    public void SampleShop_ui_project_configurations_and_sources()
    {
        SkipIfUnavailable();
        var project = Assert.Single(fixture.SampleShopUi.Projects);

        Assert.Equal(
            ("sampleshop-ui", "application", "", "src", "app", "@angular/build:application", "tsconfig.app.json", "src/main.ts", "production"),
            (project.Name, project.ProjectType, project.Root, project.SourceRoot, project.Prefix, project.Builder, project.TsConfig, project.Entry, project.DefaultConfiguration));
        Assert.Empty(project.FileReplacements);

        // Ordinal order; only development swaps the environment file (and so, in Stage 7e, the API base URL).
        Assert.Equal(["development", "production"], project.Configurations.Select(c => c.Name));
        Assert.Equal([new FileReplacement("src/environments/environment.ts", "src/environments/environment.development.ts")],
            project.Configurations[0].FileReplacements);
        Assert.Empty(project.Configurations[1].FileReplacements);

        // tsconfig.app.json includes src/**/*.ts: both environment files are compiled sources.
        Assert.Equal(
            [
                "src/app/admin/admin-dashboard.ts", "src/app/admin/admin-orders.ts", "src/app/admin/admin.guard.ts", "src/app/admin/admin.routes.ts",
                "src/app/app.config.ts", "src/app/app.routes.ts", "src/app/app.ts",
                "src/app/legacy/legacy-banner.ts", "src/app/legacy/legacy.module.ts", "src/app/models/product.ts", "src/app/not-found.ts",
                "src/app/orders/place-order.ts", "src/app/products/product-card.ts", "src/app/products/product-detail.ts",
                "src/app/products/product-list.ts", "src/app/services/auth.service.ts", "src/app/services/health.ts", "src/app/services/order.service.ts", "src/app/services/product.service.ts",
                "src/app/shared/api-version.interceptor.ts", "src/app/shared/error.interceptor.ts", "src/app/shared/highlight.directive.ts", "src/app/shared/price.pipe.ts",
                "src/app/shared/quantity-picker.ts", "src/app/shared/recently-viewed.ts",
                "src/environments/environment.development.ts", "src/environments/environment.ts", "src/main.ts",
            ],
            project.SourceFiles);
    }

    [SkippableFact]
    public void Edge_cases_projects()
    {
        SkipIfUnavailable();
        var projects = fixture.EdgeCases.Projects;
        Assert.Equal(["admin", "broken", "docs", "shared-ui"], projects.Select(p => p.Name)); // ordinal, not file order

        var admin = projects[0];
        Assert.Equal(("application", "projects/admin", "projects/admin/src", "adm", "projects/admin/tsconfig.app.json", "projects/admin/src/main.ts", "release"),
            (admin.ProjectType, admin.Root, admin.SourceRoot, admin.Prefix, admin.TsConfig, admin.Entry, admin.DefaultConfiguration));
        Assert.Equal(["production", "staging"], admin.Configurations.Select(c => c.Name));
        Assert.Equal("projects/admin/src/environments/environment.prod.ts", admin.Configurations[0].FileReplacements.Single().With);
        Assert.Equal("projects/admin/src/environments/environment.staging.ts", admin.Configurations[1].FileReplacements.Single().With); // kept, and reported missing

        // tsconfig "extends" with comments; the spec file is excluded; shared-ui files are reached through main.ts's import
        // although they are outside admin's include pattern; the file with a syntax error is still a source.
        Assert.Equal(
            [
                "projects/admin/src/app/admin-shell.ts", "projects/admin/src/app/broken-syntax.ts",
                "projects/admin/src/app/ng/edge-components.ts", "projects/admin/src/app/ng/edge-templates.ts", "projects/admin/src/app/ng/fake-decorators.ts", "projects/admin/src/app/ng/http.ts", "projects/admin/src/app/ng/routing.ts",
                "projects/admin/src/environments/environment.prod.ts", "projects/admin/src/environments/environment.ts",
                "projects/admin/src/main.ts", "projects/shared-ui/src/lib/button.ts", "projects/shared-ui/src/public-api.ts",
            ],
            admin.SourceFiles);

        var broken = projects[1];
        Assert.Equal(("projects/broken/tsconfig.app.json", 0), (broken.TsConfig, broken.SourceFiles.Count));

        var docs = projects[2];
        Assert.Equal(((string?)null, (string?)null, 0), (docs.ProjectType, docs.Builder, docs.SourceFiles.Count));

        var shared = projects[3]; // declared with "targets" instead of "architect"
        Assert.Equal(("library", "@angular/build:ng-packagr", "projects/shared-ui/ng-package.json", "projects/shared-ui/tsconfig.lib.json"),
            (shared.ProjectType, shared.Builder, shared.Entry, shared.TsConfig));
        Assert.Equal(["projects/shared-ui/src/lib/button.ts", "projects/shared-ui/src/public-api.ts"], shared.SourceFiles);
    }

    [SkippableFact]
    public void Edge_cases_diagnostics()
    {
        SkipIfUnavailable();
        Assert.Equal(new FrontendVersions(null, null, null, null, DependenciesInstalled: false), fixture.EdgeCases.Versions);
        Assert.Equal(
            [
                "Warning FE107 Frontend [] No package.json in the workspace: declared Angular and TypeScript versions are unknown.",
                "Warning FE103 Frontend [] @angular/core is not installed (no node_modules): run 'npm install' in the workspace. Without it, Angular types cannot be resolved and later analysis is limited.",
                "Warning FE105 Frontend [admin] Project 'admin', configuration 'staging': file replacement path 'projects/admin/src/environments/environment.staging.ts' does not exist.",
                "Warning FE114 Frontend [admin] Project 'admin': defaultConfiguration 'release' is not one of its build configurations.",
                "Error FE112 TypeScriptCompiler [admin] TS1109: Expression expected. @ projects/admin/src/app/broken-syntax.ts:2-2",
                "Error FE106 Frontend [broken] Project 'broken': tsConfig 'projects/broken/tsconfig.app.json' not found; its sources are not analyzed.",
                "Warning FE108 Frontend [docs] Project 'docs' has no projectType (expected \"application\" or \"library\").",
                "Info FE109 Frontend [docs] Project 'docs' has no build target; its sources are not analyzed.",
                "Warning FE120 Frontend [admin] @Component on 'ConfigDriven' takes a non-literal argument; its metadata is not analyzed. @ projects/admin/src/app/ng/edge-components.ts:12-12",
                "Warning FE121 Frontend [admin] templateUrl './missing.html' of 'MissingTemplate' does not exist (projects/admin/src/app/ng/missing.html). @ projects/admin/src/app/ng/edge-components.ts:16-17",
                "Warning FE126 Frontend [admin] @Component 'BothTemplates' sets both template and templateUrl (Angular rejects this); templateUrl is recorded. @ projects/admin/src/app/ng/edge-components.ts:20-20",
                "Info FE123 Frontend [admin] @Component 'selector' is not a string literal; it is not analyzed. @ projects/admin/src/app/ng/edge-components.ts:24-24",
                "Info FE123 Frontend [admin] @NgModule 'imports' spreads 'unknownModules()', which is not a statically known array. @ projects/admin/src/app/ng/edge-components.ts:39-39",
                "Info FE124 Frontend [admin] An Angular @Component class that is not declared at the top level of the file is not analyzed. @ projects/admin/src/app/ng/edge-components.ts:48-49",
                "Info FE125 Frontend [] 13 Angular decorator(s) recognized from their import declarations only (@angular/core is not installed, so no type information); their confidence is Medium.",
                "Info FE122 Frontend [] 6 component(s)/directive(s)/pipe(s) do not set \"standalone\" and the Angular version is unknown, so whether they are standalone is unknown (the default became true in Angular 19).",
                "Warning FE137 Frontend [admin] Constructor parameter 'options' of 'Navigator' has no class type and no @Inject token; what Angular injects is unknown. @ projects/admin/src/app/ng/routing.ts:29-29",
                "Info FE130 Frontend [admin] Route configuration 'extra' is not a statically known array; its routes are not analyzed. @ projects/admin/src/app/ng/routing.ts:12-12",
                "Warning FE132 Frontend [admin] Lazy route target import('./does-not-exist').Nope cannot be resolved to a file. @ projects/admin/src/app/ng/routing.ts:14-14",
                "Warning FE132 Frontend [admin] Lazy route target import('./edge-components').NOT_THERE has no export 'NOT_THERE' in projects/admin/src/app/ng/edge-components.ts. @ projects/admin/src/app/ng/routing.ts:16-16",
                "Info FE136 Frontend [admin] redirectTo of route 'computed' is a function; its target is not evaluated. @ projects/admin/src/app/ng/routing.ts:18-18",
                "Info FE131 Frontend [admin] Route array 'ORPHAN' is not mounted by provideRouter, RouterModule.forRoot or loadChildren; its full paths are unknown. @ projects/admin/src/app/ng/routing.ts:22-22",
                "Info FE134 Frontend [admin] navigateByUrl(url): the target URL is not statically known. @ projects/admin/src/app/ng/routing.ts:33-33",
                "Warning FE135 Frontend [admin] navigate to '/nowhere' matches no route. @ projects/admin/src/app/ng/routing.ts:35-35",
                "Info FE134 Frontend [admin] navigate to '/details' is relative (relativeTo); the route it reaches depends on the current route. @ projects/admin/src/app/ng/routing.ts:38-38",
                "Info FE133 Frontend [] 8 call site(s) could not be resolved by the type checker (untyped values or missing type information); they are listed as Unresolved.",
                "Warning FE140 Frontend [admin] Template of 'BrokenTemplate' does not parse: Parser Error: Unexpected end of expression:  total +  at the end of the expression [ total + ] in projects/admin/src/app/ng/edge-templates.ts@0:3 @ projects/admin/src/app/ng/edge-templates.ts:6-6",
                "Warning FE144 Frontend [admin] 'Undeclared' is not standalone but no NgModule of the workspace declares it; its template scope is unknown. @ projects/admin/src/app/ng/edge-templates.ts:25-26",
                "Warning FE141 Frontend [admin] '<adm-unknown>' in the template of 'UnknownThings' is not a known element: no component in its scope matches it. @ projects/admin/src/app/ng/edge-templates.ts:17-17",
                "Warning FE142 Frontend [admin] Pipe 'nopipe' in the template of 'UnknownThings' is not in its scope. @ projects/admin/src/app/ng/edge-templates.ts:18-18",
                "Info FE143 Frontend [admin] routerLink in the template of 'UnknownThings' has no effect: RouterLink is not in its scope (it is only an attribute). @ projects/admin/src/app/ng/edge-templates.ts:19-19",
                "Info FE145 Frontend [] 2 template scope(s) import something that cannot be resolved (no type information); unknown elements and pipes are not reported for them.",
            ],
            fixture.EdgeCases.Diagnostics.Select(FrontendText.Diagnostic));
    }

    [SkippableFact]
    public void Two_runs_produce_identical_inventories()
    {
        SkipIfUnavailable();
        Assert.Equal(FrontendText.Serialize(fixture.SampleShopUi), FrontendText.Serialize(fixture.SampleShopUiSecondRun));
        Assert.Equal(FrontendText.Serialize(fixture.EdgeCases), FrontendText.Serialize(fixture.EdgeCasesSecondRun));
    }

    [SkippableFact]
    public async Task Missing_workspace_and_missing_angular_json_are_errors()
    {
        SkipIfUnavailable();
        var missing = await FrontendAnalyzer.AnalyzeAsync(Path.Combine(FixturePaths.RepoRoot, "fixtures", "no-such-workspace"));
        Assert.Equal("Error FE100 Frontend [] Workspace directory '" + Path.Combine(FixturePaths.RepoRoot, "fixtures", "no-such-workspace") + "' does not exist.",
            FrontendText.Diagnostic(Assert.Single(missing.Diagnostics)));
        Assert.Empty(missing.Projects);

        // The SampleShop folder has no angular.json (the Angular workspace is its ui/ subfolder).
        var notAngular = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopDir);
        Assert.Equal(DiagnosticCodes.AngularJsonMissing, Assert.Single(notAngular.Diagnostics).Code);
    }

    [SkippableFact]
    public async Task Node_missing_is_a_diagnostic_not_an_exception()
    {
        SkipIfUnavailable();
        var result = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopUiDir, new FrontendToolOptions(NodePath: "appgraph-no-such-node"));
        var d = Assert.Single(result.Diagnostics);
        Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.NodeUnavailable), (d.Severity, d.Code));
        Assert.Empty(result.Projects);
        Assert.Null(result.Tool);
    }
}

/// <summary>Bridge behaviour that needs no Node.</summary>
public class FrontendBridgeTests
{
    private static FrontendInventory Read(string json)
        => ContractReader.Read(json, "/w", "w", []);

    [Fact]
    public async Task Tool_directory_without_the_tool_is_FE002()
    {
        var empty = Directory.CreateTempSubdirectory("appgraph-no-tool-").FullName;
        try
        {
            var result = await FrontendAnalyzer.AnalyzeAsync(FixturePaths.SampleShopUiDir, new FrontendToolOptions(ToolDirectory: empty));
            Assert.Equal(DiagnosticCodes.FrontendToolNotInstalled, Assert.Single(result.Diagnostics).Code);
        }
        finally
        {
            Directory.Delete(empty, recursive: true);
        }
    }

    [Theory]
    [InlineData("not json", "invalid JSON")]
    [InlineData("""{"contractVersion":4}""", "contract version 4, expected 5")]
    [InlineData("""{"contractVersion":5,"command":"analyze"}""", "result, tool or command missing")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"projects":[]}}""", "files or symbols missing")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[{"id":"a.ts#A","name":"A","kind":"Class","file":"a.ts"}]}}""", "symbol 'a.ts#A' is incomplete")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[{"id":"a.ts#A","kind":"Widget"}]}}""", "invalid JSON")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[]}}""", "injections, calls, routes, navigations or bootstrap missing")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[],"injections":[],"calls":[{"from":"a.ts","kind":"Call","lines":[1]}],"routes":[],"navigations":[],"bootstrap":[]}}""", "a call is incomplete")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[],"injections":[],"calls":[],"routes":[],"navigations":[],"bootstrap":[]}}""", "templates, template usages, template calls or template pipes missing")]
    [InlineData("""{"contractVersion":5,"command":"analyze","tool":{"name":"t","version":"0","typescript":"5"},"result":{"files":[],"symbols":[],"injections":[],"calls":[],"routes":[],"navigations":[],"bootstrap":[],"templates":[],"templateUsages":[],"templateCalls":[],"templatePipes":[]}}""", "httpCalls or urlRewrites missing")]
    public void Unusable_tool_output_is_FE004(string json, string why)
    {
        var d = Assert.Single(Read(json).Diagnostics);
        Assert.Equal(DiagnosticCodes.FrontendContractInvalid, d.Code);
        Assert.Contains(why, d.Message);
    }

    [Fact]
    public void Valid_output_is_mapped_and_an_unknown_severity_is_kept_as_an_error()
    {
        var inventory = Read("""
            {"contractVersion":5,"tool":{"name":"appgraph-ts","version":"0.5.0","typescript":"5.9.3"},"command":"analyze",
             "result":{"framework":"Angular","workspaceVersion":1,
                       "versions":{"angularDeclared":"^21.0.0","angularInstalled":"21.0.0","typeScriptDeclared":null,"typeScriptInstalled":null,"dependenciesInstalled":true},
                       "projects":[{"name":"a","projectType":"application","root":"","configurations":[{"name":"dev","fileReplacements":[{"replace":"x.ts","with":"y.ts"}]}],"sourceFiles":["src/main.ts"]}],
                       "files":[{"path":"src/main.ts","projects":["a"]}],"symbols":[],
                       "injections":[],"calls":[],"routes":[],"navigations":[],"bootstrap":[],
                       "templates":[],"templateUsages":[],"templateCalls":[],"templatePipes":[],"httpCalls":[],"urlRewrites":[]},
             "diagnostics":[{"severity":"Warning","code":"FE105","message":"m","project":"a","location":null},
                            {"severity":"Fatal","code":"FE999","message":"?","project":null,"location":null},
                            {"severity":"Error","code":"FE112","message":"TS1109: x","project":"a","location":{"path":"src/a.ts","startLine":2,"endLine":2}}]}
            """);

        var project = Assert.Single(inventory.Projects);
        Assert.Equal(("a", "y.ts", "src/main.ts"), (project.Name, project.Configurations.Single().FileReplacements.Single().With, project.SourceFiles.Single()));
        Assert.Equal(
            [
                "Warning FE105 Frontend [a] m",
                "Error FE999 Frontend [] (unknown severity 'Fatal' reported as Error) ?",
                "Error FE112 TypeScriptCompiler [a] TS1109: x @ src/a.ts:2-2",
            ],
            inventory.Diagnostics.Select(FrontendText.Diagnostic));
    }

    [Theory]
    [InlineData("v24.11.1\n", 24)]
    [InlineData("v18.0.0", 18)]
    [InlineData("garbage", null)]
    [InlineData("", null)]
    public void Node_version_parsing(string output, int? major)
        => Assert.Equal(major, FrontendAnalyzer.ParseNodeMajor(output));
}
