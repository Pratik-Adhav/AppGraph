using AppGraph.Core.Inventory;
using static AppGraph.Tests.Discovery.InventoryFormat;

namespace AppGraph.Tests.Discovery;

/// <summary>Stage 1b: SampleShop inventory must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DiscoveryCollection.Name)]
public class SampleShopInventoryTests(DiscoveryFixture fixture)
{
    private readonly ProjectInventory _inventory = fixture.SampleShop;

    private const string Api = "src/SampleShop.Api/SampleShop.Api.csproj";
    private const string Data = "src/SampleShop.Data/SampleShop.Data.csproj";
    private const string Services = "src/SampleShop.Services/SampleShop.Services.csproj";
    private const string Shared = "src/SampleShop.Shared/SampleShop.Shared.csproj";
    private const string Tests = "tests/SampleShop.Tests/SampleShop.Tests.csproj";

    [Fact]
    public void Solution_metadata()
    {
        Assert.Equal(FixturePaths.SampleShopSolution, _inventory.SolutionPath);
        Assert.Equal(SolutionFormat.Sln, _inventory.SolutionFormat);
    }

    [Fact]
    public void Exactly_five_projects_in_id_order()
        => Assert.Equal([Api, Data, Services, Shared, Tests], _inventory.Projects.Select(p => p.Id));

    [Fact]
    public void Nothing_skipped_and_no_diagnostics_anywhere()
    {
        Assert.Empty(_inventory.SkippedProjects);
        Assert.Empty(_inventory.AllDiagnostics);
    }

    [Theory]
    [InlineData(Api, "SampleShop.Api", ProjectKind.WebApi)]
    [InlineData(Data, "SampleShop.Data", ProjectKind.ClassLibrary)]
    [InlineData(Services, "SampleShop.Services", ProjectKind.ClassLibrary)]
    [InlineData(Shared, "SampleShop.Shared", ProjectKind.ClassLibrary)]
    [InlineData(Tests, "SampleShop.Tests", ProjectKind.Test)]
    public void Name_kind_and_full_path(string id, string name, ProjectKind kind)
    {
        var project = Get(id);
        Assert.Equal(name, project.Name);
        Assert.Equal(kind, project.Kind);
        Assert.Equal(Path.Combine(FixturePaths.SampleShopDir, id), project.FullPath);
    }

    [Theory]
    [InlineData(Api, "net9.0")]
    [InlineData(Data, "net9.0")]
    [InlineData(Services, "net9.0")]
    [InlineData(Shared, "net8.0", "net9.0")]
    [InlineData(Tests, "net9.0")]
    public void Target_frameworks(string id, params string[] tfms)
        => Assert.Equal(tfms, Get(id).TargetFrameworks);

    [Fact]
    public void Project_references_are_direct_only()
    {
        Assert.Equal([$"{Services} [net9.0]"], Refs(Get(Api)));
        Assert.Empty(Get(Data).ProjectReferences);
        Assert.Equal([$"{Data} [net9.0]"], Refs(Get(Services)));
        Assert.Empty(Get(Shared).ProjectReferences);
        Assert.Equal([$"{Services} [net9.0]"], Refs(Get(Tests)));

        Assert.Equal(3, _inventory.Projects.Sum(p => p.ProjectReferences.Count));
    }

    [Fact]
    public void Package_references_are_direct_with_declared_versions()
    {
        Assert.Equal(["Microsoft.AspNetCore.OpenApi 9.0.10 [net9.0]"], Pkgs(Get(Api)));
        Assert.Equal(["Dapper 2.1.66 [net9.0]", "Microsoft.Data.SqlClient 6.0.2 [net9.0]", "Microsoft.EntityFrameworkCore.SqlServer 9.0.22 [net9.0]"], Pkgs(Get(Data)));
        Assert.Empty(Get(Services).PackageReferences);
        Assert.Empty(Get(Shared).PackageReferences);
        Assert.Equal(
            ["Microsoft.NET.Test.Sdk 17.14.1 [net9.0]", "xunit 2.9.3 [net9.0]", "xunit.runner.visualstudio 3.1.4 [net9.0]"],
            Pkgs(Get(Tests)));

        Assert.Equal(7, _inventory.Projects.Sum(p => p.PackageReferences.Count));
    }

    [Theory]
    [InlineData(Api, 5)]
    [InlineData(Data, 18)]
    [InlineData(Services, 7)]
    [InlineData(Shared, 3)] // same 3 files in both TFMs: deduped
    [InlineData(Tests, 1)]  // Microsoft.NET.Test.Sdk's injected Program.cs is excluded
    public void Source_document_counts(string id, int expected)
        => Assert.Equal(expected, Get(id).SourceDocumentCount);

    private InventoryProject Get(string id) => Assert.Single(_inventory.Projects, p => p.Id == id);
}
