using AppGraph.Core.Database;

namespace AppGraph.ConsoleHost;

internal static class SqlRelationshipPrinter
{
    public static void Print(SqlRelationshipInventory r, TextWriter output)
    {
        TextTable.Write(output, ["Module", "Analyzability", "Reads", "Writes", "Calls", "Columns"],
            r.Modules.Select(m => new[]
            {
                m.ModuleId,
                m.Analyzability.ToString(),
                r.Reads.Count(e => e.ModuleId == m.ModuleId).ToString(),
                r.Writes.Count(e => e.ModuleId == m.ModuleId).ToString(),
                r.Calls.Count(e => e.ModuleId == m.ModuleId).ToString(),
                r.ColumnAccesses.Count(e => e.ModuleId == m.ModuleId).ToString(),
            }).ToList());

        var disagreements = r.DependencyCheck.Count(c => c.Agreement != DependencyAgreement.Agree);
        output.WriteLine();
        output.WriteLine($"Cross-check with sys.sql_expression_dependencies: {r.DependencyCheck.Count - disagreements} agree, {disagreements} disagree");

        output.WriteLine();
        output.WriteLine($"Diagnostics: {r.Diagnostics.Count}");
        foreach (var d in r.Diagnostics)
        {
            var where = d.Location is null ? "" : $" [{d.Location.Path}:{d.Location.StartLine}]";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{where}: {d.Message}");
        }
    }
}
