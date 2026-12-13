using AppGraph.Core.Database;

namespace AppGraph.ConsoleHost;

internal static class DatabasePrinter
{
    public static void Print(DatabaseInventory db, TextWriter output)
    {
        output.WriteLine($"Database: {db.DatabaseName}");
        TextTable.Write(output, ["Object", "Count"],
        [
            ["Schemas", db.Schemas.Count.ToString()],
            ["Tables", db.Tables.Count.ToString()],
            ["Columns (tables)", db.Tables.Sum(t => t.Columns.Count).ToString()],
            ["Foreign keys", db.ForeignKeys.Count.ToString()],
            ["Views", db.Views.Count.ToString()],
            ["Procedures", db.Procedures.Count.ToString()],
            ["Functions", db.Functions.Count.ToString()],
            ["Dependencies", db.Dependencies.Count.ToString()],
        ]);

        output.WriteLine();
        output.WriteLine($"Diagnostics: {db.Diagnostics.Count}");
        foreach (var d in db.Diagnostics)
            output.WriteLine($"  {d.Severity,-7} {d.Code}: {d.Message}");
    }
}
