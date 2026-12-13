namespace AppGraph.Tests;

/// <summary>Stage 1a: guards that the SampleShop fixture is present where later stages expect it.</summary>
public class FixtureLayoutTests
{
    [Fact]
    public void SampleShop_solution_exists()
        => Assert.True(File.Exists(FixturePaths.SampleShopSolution), FixturePaths.SampleShopSolution);

    [Theory]
    [InlineData("src/SampleShop.Api/SampleShop.Api.csproj")]
    [InlineData("src/SampleShop.Services/SampleShop.Services.csproj")]
    [InlineData("src/SampleShop.Data/SampleShop.Data.csproj")]
    [InlineData("src/SampleShop.Shared/SampleShop.Shared.csproj")]
    [InlineData("tests/SampleShop.Tests/SampleShop.Tests.csproj")]
    public void SampleShop_project_file_exists(string relativePath)
    {
        var path = Path.Combine(FixturePaths.SampleShopDir, relativePath);
        Assert.True(File.Exists(path), path);
    }
}
