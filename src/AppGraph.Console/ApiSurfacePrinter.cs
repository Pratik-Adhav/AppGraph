using AppGraph.Core.Api;

namespace AppGraph.ConsoleHost;

internal static class ApiSurfacePrinter
{
    public static void Print(ApiSurface api, TextWriter output)
    {
        output.WriteLine($"Controllers: {api.Controllers.Count}");
        foreach (var c in api.Controllers)
            output.WriteLine($"  {c.TypeId}  name={c.Name}{(c.Area is null ? "" : $" area={c.Area}")} api={c.IsApiController} [{c.DetectedBy}, {c.Confidence}]");

        output.WriteLine();
        TextTable.Write(output, ["Endpoint", "Source", "Handler", "From"],
            api.Exposes.Select(e => new[] { e.EndpointId, e.Source.ToString(), e.HandlerKind.ToString(), e.FromId }).ToList());

        if (api.ConventionalRoutes.Count > 0)
        {
            output.WriteLine();
            output.WriteLine("Conventional routes:");
            foreach (var r in api.ConventionalRoutes)
                output.WriteLine($"  {r.Name}: {r.Pattern}{(r.Area is null ? "" : $" (area {r.Area})")} at {r.Location.Path}:{r.Location.StartLine}");
        }

        output.WriteLine();
        TextTable.Write(output, ["Type", "Role", "Confidence", "Rule"],
            api.TypeRoles.Select(r => new[] { r.TypeId, r.Role.ToString(), r.Confidence.ToString(), r.Rule.ToString() }).ToList());

        output.WriteLine();
        output.WriteLine($"Diagnostics: {api.Diagnostics.Count}");
        foreach (var d in api.Diagnostics)
        {
            var where = d.Location is null ? "" : $" at {d.Location.Path}:{d.Location.StartLine}";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{where}: {d.Message}");
        }
    }
}
