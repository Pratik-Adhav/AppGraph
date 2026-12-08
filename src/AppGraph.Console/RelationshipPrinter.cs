using AppGraph.Core.Relationships;

namespace AppGraph.ConsoleHost;

internal static class RelationshipPrinter
{
    public static void Print(RelationshipInventory r, TextWriter output)
    {
        var calls = r.Calls;
        TextTable.Write(output, ["Relationship", "Count"],
        [
            ["DEPENDS_ON (project)", r.ProjectDependencies.Count.ToString()],
            ["INHERITS", r.TypeRelationships.Count(t => t.Kind == TypeRelationshipKind.Inherits).ToString()],
            ["IMPLEMENTS", r.TypeRelationships.Count(t => t.Kind == TypeRelationshipKind.Implements).ToString()],
            ["CALLS -> solution member", calls.Count(c => c.TargetKind == CallTargetKind.SolutionMember).ToString()],
            ["CALLS -> synthesized member", calls.Count(c => c.TargetKind == CallTargetKind.SynthesizedMember).ToString()],
            ["CALLS -> external", calls.Count(c => c.TargetKind == CallTargetKind.External).ToString()],
            ["Interface/override links", r.MemberImplementations.Count.ToString()],
            ["USES (solution types)", r.TypeUsages.Count.ToString()],
            ["USES (external types)", r.ExternalTypeUsages.Count.ToString()],
            ["Constructor injections", r.ConstructorInjections.Count.ToString()],
            ["DI bindings", r.DiBindings.Count.ToString()],
        ]);

        if (r.DiBindings.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("DI bindings:");
            foreach (var b in r.DiBindings)
                output.WriteLine($"  {b.Lifetime,-9} {b.Service.Display} -> {b.Implementation?.Display ?? "(factory)"} [{b.ImplementationKind}] at {b.Location.Path}:{b.Location.StartLine}");
        }

        output.WriteLine();
        output.WriteLine($"Diagnostics: {r.Diagnostics.Count}");
        foreach (var d in r.Diagnostics)
        {
            var where = d.Location is null ? "" : $" at {d.Location.Path}:{d.Location.StartLine}";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{where}: {d.Message}");
        }
    }
}
