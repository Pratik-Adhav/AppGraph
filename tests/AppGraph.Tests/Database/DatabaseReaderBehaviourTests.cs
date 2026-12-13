using AppGraph.Core.Diagnostics;
using AppGraph.DbAnalysis;

namespace AppGraph.Tests.Database;

/// <summary>Layer 3a behaviour that needs no database.</summary>
public class DatabaseReaderBehaviourTests
{
    [Fact]
    public async Task Connection_failure_is_a_diagnostic_not_an_exception()
    {
        // Port 1 on localhost: nothing listens there, so the connection is refused quickly.
        var inventory = await DatabaseCatalogReader.ReadAsync(
            "Server=localhost,1;Database=Nope;User Id=x;Password=y;Encrypt=False;Connect Timeout=2");

        var diagnostic = Assert.Single(inventory.Diagnostics);
        Assert.Equal((DiagnosticCodes.DatabaseConnectionFailed, DiagnosticSeverity.Error), (diagnostic.Code, diagnostic.Severity));
        Assert.Contains("'Nope'", diagnostic.Message);
        Assert.DoesNotContain("y;", diagnostic.Message); // the password is never echoed
        Assert.Empty(inventory.Tables);
        Assert.Equal("Nope", inventory.DatabaseName);
    }
}
