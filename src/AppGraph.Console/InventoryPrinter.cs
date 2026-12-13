using AppGraph.Core.Inventory;

namespace AppGraph.ConsoleHost;

internal static class InventoryPrinter
{
    public static void Print(ProjectInventory inventory, TextWriter output)
    {
        output.WriteLine($"Solution: {inventory.SolutionPath} ({inventory.SolutionFormat})");
        output.WriteLine();

        var rows = inventory.Projects.Select(p => new[]
        {
            p.Id,
            p.Kind.ToString(),
            string.Join(";", p.TargetFrameworks),
            p.ProjectReferences.Count.ToString(),
            p.PackageReferences.Count.ToString(),
            p.SourceDocumentCount?.ToString() ?? "?",
            p.Diagnostics.Count.ToString(),
        }).ToList();
        TextTable.Write(output, ["Project", "Kind", "TFMs", "ProjRefs", "Packages", "Docs", "Diags"], rows);

        if (inventory.SkippedProjects.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Skipped:");
            TextTable.Write(output, ["Project", "Reason"],
                inventory.SkippedProjects.Select(s => new[] { s.Id, s.Reason.ToString() }).ToList());
        }

        var diagnostics = inventory.AllDiagnostics.ToList();
        output.WriteLine();
        output.WriteLine($"Diagnostics: {diagnostics.Count}");
        foreach (var d in diagnostics)
        {
            var scope = d.ProjectId is null ? "" : $" [{d.ProjectId}]";
            output.WriteLine($"  {d.Severity,-7} {d.Code} {d.Source}{scope}: {d.Message}");
        }
    }
}
