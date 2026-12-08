using AppGraph.Core.Code;

namespace AppGraph.ConsoleHost;

internal static class CodeInventoryPrinter
{
    public static void Print(CodeInventory types, TextWriter output)
    {
        string Count(string projectId, TypeKind kind) => types.Types.Count(t => t.ProjectId == projectId && t.Kind == kind).ToString();

        var rows = types.AnalyzedProjectIds.Select(id => new[]
        {
            id,
            types.Namespaces.Count(n => n.ProjectId == id).ToString(),
            types.Types.Count(t => t.ProjectId == id).ToString(),
            Count(id, TypeKind.Class),
            Count(id, TypeKind.Record),
            Count(id, TypeKind.Interface),
            Count(id, TypeKind.Struct),
            Count(id, TypeKind.RecordStruct),
            Count(id, TypeKind.Enum),
            Count(id, TypeKind.Delegate),
            types.Edges.Count(e => e.FromTypeId.StartsWith(id + "|", StringComparison.Ordinal)).ToString(),
            types.ExternalReferences.Count(e => e.FromTypeId.StartsWith(id + "|", StringComparison.Ordinal)).ToString(),
            types.ExcludedTypes.Count(e => e.ProjectId == id).ToString(),
        }).ToList();

        rows.Add(
        [
            "TOTAL",
            types.Namespaces.Count.ToString(),
            types.Types.Count.ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Class).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Record).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Interface).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Struct).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.RecordStruct).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Enum).ToString(),
            types.Types.Count(t => t.Kind == TypeKind.Delegate).ToString(),
            types.Edges.Count.ToString(),
            types.ExternalReferences.Count.ToString(),
            types.ExcludedTypes.Count.ToString(),
        ]);

        TextTable.Write(output,
            ["Project", "NS", "Types", "Class", "Record", "Iface", "Struct", "RecStruct", "Enum", "Deleg", "Edges", "External", "Excluded"],
            rows);

        output.WriteLine();
        string MemberCount(string? projectId, params MemberKind[] kinds)
            => types.Members.Count(m => (projectId is null || m.ProjectId == projectId) && kinds.Contains(m.Kind)).ToString();
        var memberRows = types.AnalyzedProjectIds.Cast<string?>().Append(null).Select(id => new[]
        {
            id ?? "TOTAL",
            types.Members.Count(m => id is null || m.ProjectId == id).ToString(),
            MemberCount(id, MemberKind.Method),
            MemberCount(id, MemberKind.Constructor, MemberKind.Destructor),
            MemberCount(id, MemberKind.Property, MemberKind.Indexer),
            MemberCount(id, MemberKind.Operator, MemberKind.Conversion),
            MemberCount(id, MemberKind.LocalFunction),
            types.Members.Count(m => (id is null || m.ProjectId == id) && m.ImplementedInterfaceMembers.Count > 0).ToString(),
            types.ExcludedMembers.Count(m => id is null || m.ProjectId == id).ToString(),
        }).ToList();
        TextTable.Write(output,
            ["Project", "Members", "Methods", "Ctors", "Props", "Operators", "Locals", "ImplIface", "Excluded"],
            memberRows);

        if (types.ExcludedTypes.Count + types.ExcludedMembers.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Excluded (generated):");
            foreach (var e in types.ExcludedTypes)
                output.WriteLine($"  {e.Id}  [{e.Reason}: {e.Detail}]");
            foreach (var e in types.ExcludedMembers)
                output.WriteLine($"  {e.Id}  [{e.Reason}: {e.Detail}]");
        }

        output.WriteLine();
        output.WriteLine($"Diagnostics: {types.Diagnostics.Count}");
        foreach (var d in types.Diagnostics)
        {
            var scope = d.ProjectId is null ? "" : $" [{d.ProjectId}]";
            output.WriteLine($"  {d.Severity,-7} {d.Code} {d.Source}{scope}: {d.Message}");
        }
    }
}
