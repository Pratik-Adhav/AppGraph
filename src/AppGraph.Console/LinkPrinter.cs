using AppGraph.Core.Links;

namespace AppGraph.ConsoleHost;

internal static class LinkPrinter
{
    public static void Print(CodeDbLinkInventory links, TextWriter output)
    {
        output.WriteLine($"EF Core mappings: {links.EfMappings.Count}");
        foreach (var m in links.EfMappings)
            output.WriteLine($"  {m.EntityTypeId} -> {m.TableId ?? m.MappedName + " (missing)"} [{m.Rule}]");

        output.WriteLine();
        TextTable.Write(output, ["Member", "Edge", "Target", "Technology", "Via"],
            links.Executes.Select(e => new[] { e.MemberId, "EXECUTES", e.ProcedureId, e.Technology.ToString(), e.Via.ToString() })
                .Concat(links.TableAccesses.Select(a => new[]
                {
                    a.MemberId, a.Access == TableAccessKind.Read ? "READS" : $"WRITES {a.Operation}", a.ObjectId, a.Technology.ToString(), a.Via.ToString(),
                }))
                .OrderBy(r => r[0], StringComparer.Ordinal).ThenBy(r => r[2], StringComparer.Ordinal).ToList());

        output.WriteLine();
        output.WriteLine($"Diagnostics: {links.Diagnostics.Count}");
        foreach (var d in links.Diagnostics)
        {
            var where = d.Location is null ? "" : $" at {d.Location.Path}:{d.Location.StartLine}";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{where}: {d.Message}");
        }
    }
}
