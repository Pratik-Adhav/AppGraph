using System.Diagnostics;
using AppGraph.CodeAnalysis;
using AppGraph.Core.Code;
using AppGraph.Core.Inventory;
using AppGraph.Discovery;

namespace AppGraph.Tests.Discovery;

/// <summary>
/// Runs discovery once per input and shares the results across tests (MSBuild evaluation and the Roslyn build host
/// are expensive). SampleShop is restored first so results do not depend on whether someone built it.
/// DiscoveryEdgeCases is deliberately never restored (see its EXPECTED.md).
/// </summary>
public sealed class DiscoveryFixture : IAsyncLifetime
{
    /// <summary>Kept alive for the whole test run so tests can inspect Roslyn compilations.</summary>
    public LoadedSolution SampleShopLoaded { get; private set; } = null!;
    public ProjectInventory SampleShop => SampleShopLoaded.Inventory;
    public CodeInventory SampleShopTypes { get; private set; } = null!;
    public AppGraph.Core.Relationships.RelationshipInventory SampleShopRelationships { get; private set; } = null!;
    public AppGraph.Core.Relationships.RelationshipInventory SampleShopRelationshipsSecondRun { get; private set; } = null!;
    public AppGraph.Core.Api.ApiSurface SampleShopApi { get; private set; } = null!;
    public AppGraph.Core.Api.ApiSurface SampleShopApiSecondRun { get; private set; } = null!;
    public ProjectInventory SampleShopSecondRun { get; private set; } = null!;
    public CodeInventory SampleShopTypesSecondRun { get; private set; } = null!;
    public ProjectInventory SampleShopSlnx { get; private set; } = null!;
    public ProjectInventory EdgeCases { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await RestoreAsync(FixturePaths.SampleShopSolution);

        SampleShopLoaded = await SolutionDiscovery.LoadAsync(FixturePaths.SampleShopSolution);
        var analysis = await CodeInventoryBuilder.AnalyzeAsync(SampleShopLoaded);
        SampleShopTypes = analysis.Code;
        SampleShopRelationships = analysis.Relationships;
        SampleShopApi = await ApiSurfaceBuilder.BuildAsync(SampleShopLoaded, analysis);

        using (var second = await SolutionDiscovery.LoadAsync(FixturePaths.SampleShopSolution))
        {
            SampleShopSecondRun = second.Inventory;
            var secondAnalysis = await CodeInventoryBuilder.AnalyzeAsync(second);
            SampleShopTypesSecondRun = secondAnalysis.Code;
            SampleShopRelationshipsSecondRun = secondAnalysis.Relationships;
            SampleShopApiSecondRun = await ApiSurfaceBuilder.BuildAsync(second, secondAnalysis);
        }

        SampleShopSlnx = await SolutionDiscovery.DiscoverAsync(FixturePaths.SampleShopSlnx);
        EdgeCases = await SolutionDiscovery.DiscoverAsync(FixturePaths.EdgeCasesSolution);
    }

    public Task DisposeAsync()
    {
        SampleShopLoaded?.Dispose();
        return Task.CompletedTask;
    }

    private static async Task RestoreAsync(string solution)
    {
        var psi = new ProcessStartInfo("dotnet", ["restore", solution])
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(psi)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        if (process.ExitCode != 0)
            throw new InvalidOperationException(
                $"dotnet restore {solution} failed ({process.ExitCode}):\n{await stdout}\n{await stderr}");
    }
}

[CollectionDefinition(Name)]
public sealed class DiscoveryCollection : ICollectionFixture<DiscoveryFixture>
{
    public const string Name = "Discovery";
}
