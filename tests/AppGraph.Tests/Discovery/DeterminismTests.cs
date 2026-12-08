using System.Text.Json;
using System.Text.Json.Serialization;

namespace AppGraph.Tests.Discovery;

[Collection(DiscoveryCollection.Name)]
public class DeterminismTests(DiscoveryFixture fixture)
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new JsonStringEnumConverter() } };

    [Fact]
    public void Two_consecutive_runs_produce_identical_ids()
        => Assert.Equal(
            fixture.SampleShop.Projects.Select(p => p.Id),
            fixture.SampleShopSecondRun.Projects.Select(p => p.Id));

    [Fact]
    public void Two_consecutive_runs_produce_identical_inventories()
        => Assert.Equal(
            JsonSerializer.Serialize(fixture.SampleShop, Json),
            JsonSerializer.Serialize(fixture.SampleShopSecondRun, Json));

    [Fact]
    public void Slnx_and_sln_produce_identical_projects()
    {
        Assert.Equal(Core.Inventory.SolutionFormat.Slnx, fixture.SampleShopSlnx.SolutionFormat);
        Assert.Empty(fixture.SampleShopSlnx.AllDiagnostics);
        Assert.Equal(
            JsonSerializer.Serialize(fixture.SampleShop.Projects, Json),
            JsonSerializer.Serialize(fixture.SampleShopSlnx.Projects, Json));
    }

    [Fact]
    public void Ids_are_relative_forward_slash_paths()
    {
        foreach (var p in fixture.SampleShop.Projects)
        {
            Assert.False(Path.IsPathRooted(p.Id), p.Id);
            Assert.DoesNotContain('\\', p.Id);
            Assert.All(p.ProjectReferences, r => Assert.DoesNotContain('\\', r.ProjectId));
        }
    }
}
