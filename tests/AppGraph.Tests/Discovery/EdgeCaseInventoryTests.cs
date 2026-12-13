using AppGraph.Core.Diagnostics;
using AppGraph.Core.Inventory;
using static AppGraph.Tests.Discovery.InventoryFormat;

namespace AppGraph.Tests.Discovery;

/// <summary>Stage 1b: fixtures/DiscoveryEdgeCases must match its EXPECTED.md.</summary>
[Collection(DiscoveryCollection.Name)]
public class EdgeCaseInventoryTests(DiscoveryFixture fixture)
{
    private readonly ProjectInventory _inventory = fixture.EdgeCases;

    [Fact]
    public void Fixture_has_not_been_restored()
    {
        // Several expectations (DISC025, Test-kind fallback) rely on this fixture never being restored.
        var assets = Directory.GetFiles(FixturePaths.EdgeCasesDir, "project.assets.json", SearchOption.AllDirectories);
        Assert.True(assets.Length == 0,
            "DiscoveryEdgeCases must not be restored; delete its obj/ folders. Found: " + string.Join(", ", assets));
    }

    [Fact]
    public void Analyzable_projects()
        => Assert.Equal(
            [
                "src/BadSdk/BadSdk.csproj",
                "src/ConsoleApp/ConsoleApp.csproj",
                "src/CpmLib/CpmLib.csproj",
                "src/DesktopApp/DesktopApp.csproj",
                "src/Lib/Lib.csproj",
                "src/MultiLib/MultiLib.csproj",
                "src/SdkElementLib/SdkElementLib.csproj",
                "src/SdkImportLib/SdkImportLib.csproj",
                "src/UnitTests/UnitTests.csproj",
            ],
            _inventory.Projects.Select(p => p.Id));

    [Fact]
    public void Unsupported_entries_are_reported_as_skipped_not_failed()
    {
        Assert.Equal(
            [
                ("db/ShopDb/ShopDb.sqlproj", SkipReason.SqlProject),
                ("legacy/LegacyLib/LegacyLib.csproj", SkipReason.LegacyNonSdkProject),
                ("missing/Ghost/Ghost.csproj", SkipReason.FileNotFound),
                ("shared/SharedCode/SharedCode.shproj", SkipReason.SharedProject),
                ("src/Broken/Broken.csproj", SkipReason.InvalidProjectFile),
                ("src/VbLib/VbLib.vbproj", SkipReason.UnsupportedProjectType),
            ],
            _inventory.SkippedProjects.Select(s => (s.Id, s.Reason)));

        // Exactly one diagnostic per skipped entry, attributed to it, and nothing else at solution level
        // (MSBuildWorkspace never sees skipped entries, so they are not reported twice).
        Assert.Equal(
            [
                ("db/ShopDb/ShopDb.sqlproj", DiagnosticCodes.SqlProjectUnsupported, DiagnosticSeverity.Warning),
                ("legacy/LegacyLib/LegacyLib.csproj", DiagnosticCodes.LegacyProjectUnsupported, DiagnosticSeverity.Warning),
                ("missing/Ghost/Ghost.csproj", DiagnosticCodes.ProjectFileNotFound, DiagnosticSeverity.Error),
                ("shared/SharedCode/SharedCode.shproj", DiagnosticCodes.SharedProjectUnsupported, DiagnosticSeverity.Warning),
                ("src/Broken/Broken.csproj", DiagnosticCodes.ProjectFileInvalid, DiagnosticSeverity.Error),
                ("src/VbLib/VbLib.vbproj", DiagnosticCodes.ProjectTypeUnsupported, DiagnosticSeverity.Warning),
            ],
            _inventory.Diagnostics.Select(d => (d.ProjectId!, d.Code, d.Severity)));
    }

    [Theory]
    [InlineData("src/BadSdk/BadSdk.csproj", ProjectKind.Unknown)]
    [InlineData("src/ConsoleApp/ConsoleApp.csproj", ProjectKind.Console)]
    [InlineData("src/CpmLib/CpmLib.csproj", ProjectKind.ClassLibrary)]
    [InlineData("src/DesktopApp/DesktopApp.csproj", ProjectKind.Unknown)]
    [InlineData("src/Lib/Lib.csproj", ProjectKind.ClassLibrary)]
    [InlineData("src/MultiLib/MultiLib.csproj", ProjectKind.ClassLibrary)]
    [InlineData("src/SdkElementLib/SdkElementLib.csproj", ProjectKind.ClassLibrary)]
    [InlineData("src/SdkImportLib/SdkImportLib.csproj", ProjectKind.ClassLibrary)]
    [InlineData("src/UnitTests/UnitTests.csproj", ProjectKind.Test)]
    public void Kinds(string id, ProjectKind kind) => Assert.Equal(kind, Get(id).Kind);

    [Fact]
    public void Unknown_kinds_carry_a_reason()
    {
        Assert.Equal("OutputType=WinExe (desktop application) is not a V1 kind", Get("src/DesktopApp/DesktopApp.csproj").KindReason);
        Assert.Equal("Project evaluation failed; see diagnostics.", Get("src/BadSdk/BadSdk.csproj").KindReason);
    }

    [Fact]
    public void Test_kind_falls_back_to_test_sdk_reference_when_not_restored()
        => Assert.StartsWith("References Microsoft.NET.Test.Sdk", Get("src/UnitTests/UnitTests.csproj").KindReason);

    [Fact]
    public void Evaluation_failure_is_reported_and_project_not_loaded()
    {
        var bad = Get("src/BadSdk/BadSdk.csproj");
        Assert.Empty(bad.TargetFrameworks);
        Assert.Null(bad.SourceDocumentCount);
        Assert.Contains(bad.Diagnostics, d => d.Code == DiagnosticCodes.EvaluationFailed
                                              && d.Severity == DiagnosticSeverity.Error
                                              && d.Message.Contains("MSB4236"));
        Assert.Contains(bad.Diagnostics, d => d.Code == DiagnosticCodes.ProjectNotLoadedByWorkspace);
        Assert.Contains(bad.Diagnostics, d => d.Code == DiagnosticCodes.KindUnknown);
    }

    [Fact]
    public void Project_references_resolve_and_are_validated()
    {
        var app = Get("src/ConsoleApp/ConsoleApp.csproj");
        Assert.Equal(
            [
                "legacy/LegacyLib/LegacyLib.csproj [net9.0]",       // in solution (skipped): no warning
                "src/Lib/Lib.csproj [net9.0]",
                "src/Missing/Missing.csproj [net9.0]",             // DISC023
                "src/NotInSolution/NotInSolution.csproj [net9.0]", // DISC024
            ],
            Refs(app));

        Assert.Equal(
            [DiagnosticCodes.ProjectReferenceFileNotFound, DiagnosticCodes.ProjectReferenceNotInSolution, DiagnosticCodes.ProjectNotRestored],
            DiscoveryCodes(app));
        Assert.Contains("src/Missing/Missing.csproj", Single(app, DiagnosticCodes.ProjectReferenceFileNotFound).Message);
        Assert.Contains("src/NotInSolution/NotInSolution.csproj", Single(app, DiagnosticCodes.ProjectReferenceNotInSolution).Message);

        // The broken references also make the design-time build fail; that is captured, attributed to ConsoleApp. The project
        // still loaded with its documents, so it is a warning (DISC034), not a load error (DISC030).
        Assert.Contains(app.Diagnostics, d => d is { Code: DiagnosticCodes.WorkspaceFailureProjectLoaded, Severity: DiagnosticSeverity.Warning } && d.ProjectId == app.Id);
        Assert.DoesNotContain(app.Diagnostics, d => d.Code == DiagnosticCodes.WorkspaceFailure);
    }

    [Fact]
    public void Multi_targeted_project_is_one_entry_with_per_tfm_references()
    {
        var multi = Get("src/MultiLib/MultiLib.csproj");
        Assert.Equal(["net8.0", "net9.0"], multi.TargetFrameworks);
        Assert.Equal(["src/Lib/Lib.csproj [net9.0]"], Refs(multi));
        Assert.Equal(
            [
                "Humanizer.Core <none> [net8.0;net9.0]",
                "Newtonsoft.Json 13.0.3 [net8.0;net9.0]",
                "System.Text.Json 8.0.5 [net8.0]",
            ],
            Pkgs(multi));
        Assert.Equal(
            [DiagnosticCodes.PackageVersionMissing, DiagnosticCodes.PackageVersionMissing, DiagnosticCodes.ProjectNotRestored],
            DiscoveryCodes(multi));
        Assert.Equal(1, multi.SourceDocumentCount);
    }

    [Fact]
    public void Central_package_management_versions_are_resolved()
    {
        var cpm = Get("src/CpmLib/CpmLib.csproj");
        Assert.Equal(["Dapper 2.1.66 [net9.0]", "Polly <none> [net9.0]", "Serilog 3.1.1 [net9.0]"], Pkgs(cpm));
        Assert.Contains("Polly", Single(cpm, DiagnosticCodes.PackageVersionMissing).Message);
    }

    [Theory]
    [InlineData("src/SdkElementLib/SdkElementLib.csproj")]
    [InlineData("src/SdkImportLib/SdkImportLib.csproj")]
    public void Alternative_sdk_spellings_are_sdk_style(string id)
    {
        var project = Get(id);
        Assert.Equal(["net9.0"], project.TargetFrameworks);
        Assert.Equal([DiagnosticCodes.ProjectNotRestored], DiscoveryCodes(project));
    }

    private InventoryProject Get(string id) => Assert.Single(_inventory.Projects, p => p.Id == id);

    private static AnalysisDiagnostic Single(InventoryProject p, string code) => Assert.Single(p.Diagnostics, d => d.Code == code);

    /// <summary>
    /// Codes excluding MSBuildWorkspace ones, whose wording/count depends on the machine (e.g. Mono presence).
    /// </summary>
    private static List<string> DiscoveryCodes(InventoryProject p)
        => p.Diagnostics.Where(d => d.Source != DiagnosticSource.MSBuildWorkspace).Select(d => d.Code).ToList();
}
