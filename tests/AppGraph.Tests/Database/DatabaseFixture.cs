using AppGraph.Core.Database;
using AppGraph.DbAnalysis;
using Microsoft.Data.SqlClient;

namespace AppGraph.Tests.Database;

/// <summary>
/// Reads SampleShopDb (deployed by fixtures/SampleShop/db/deploy.sh) twice as appgraph_reader. Without
/// APPGRAPH_SQL_PASSWORD the database tests are reported as skipped, with the reason. With it set, a connection failure is a
/// test failure, never a skip.
/// </summary>
public sealed class DatabaseFixture : IAsyncLifetime
{
    public const string PasswordVariable = "APPGRAPH_SQL_PASSWORD";

    public const string ConnectionString =
        "Server=localhost,1433;Database=SampleShopDb;User Id=appgraph_reader;Encrypt=True;TrustServerCertificate=True;Connect Timeout=10";

    public string? SkipReason { get; private set; }
    public DatabaseInventory Inventory { get; private set; } = null!;
    public DatabaseInventory SecondRun { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        var password = Environment.GetEnvironmentVariable(PasswordVariable);
        if (string.IsNullOrEmpty(password))
        {
            SkipReason = $"{PasswordVariable} is not set; deploy SampleShopDb first (fixtures/SampleShop/db/README.md).";
            return;
        }

        var connectionString = new SqlConnectionStringBuilder(ConnectionString) { Password = password }.ConnectionString;
        Inventory = await DatabaseCatalogReader.ReadAsync(connectionString);
        SecondRun = await DatabaseCatalogReader.ReadAsync(connectionString);
    }

    public Task DisposeAsync() => Task.CompletedTask;
}

[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<DatabaseFixture>
{
    public const string Name = "Database";
}
