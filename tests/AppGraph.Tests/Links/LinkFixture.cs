using AppGraph.CodeAnalysis;
using AppGraph.Core.Links;
using AppGraph.DbAnalysis;
using AppGraph.Discovery;
using AppGraph.Tests.Database;
using Microsoft.Data.SqlClient;

namespace AppGraph.Tests.Links;

/// <summary>SampleShop solution + SampleShopDb catalog, linked twice (Layer 3c). Skipped without APPGRAPH_SQL_PASSWORD.</summary>
public sealed class LinkFixture : IAsyncLifetime
{
    public string? SkipReason { get; private set; }
    public CodeDbLinkInventory Links { get; private set; } = null!;
    public CodeDbLinkInventory SecondRun { get; private set; } = null!;

    /// <summary>All inputs of the full (code + database) graph.</summary>
    public AppGraph.Graph.GraphInputs GraphInputs { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var password = Environment.GetEnvironmentVariable(DatabaseFixture.PasswordVariable);
        if (string.IsNullOrEmpty(password))
        {
            SkipReason = $"{DatabaseFixture.PasswordVariable} is not set; deploy SampleShopDb first (fixtures/SampleShop/db/README.md).";
            return;
        }

        var database = await DatabaseCatalogReader.ReadAsync(
            new SqlConnectionStringBuilder(DatabaseFixture.ConnectionString) { Password = password }.ConnectionString);
        using var loaded = await SolutionDiscovery.LoadAsync(FixturePaths.SampleShopSolution);
        var analysis = await CodeInventoryBuilder.AnalyzeAsync(loaded);
        Links = await CodeDbLinker.LinkAsync(loaded, analysis, database);
        SecondRun = await CodeDbLinker.LinkAsync(loaded, analysis, database);
        var api = await ApiSurfaceBuilder.BuildAsync(loaded, analysis);
        GraphInputs = new AppGraph.Graph.GraphInputs(loaded.Inventory, analysis, api, database, SqlModuleAnalyzer.Analyze(database), Links);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition(Name)]
public sealed class LinkCollection : ICollectionFixture<LinkFixture>
{
    public const string Name = "Links";
}
