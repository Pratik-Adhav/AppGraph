using AppGraph.Core.Frontend;

namespace AppGraph.ConsoleHost;

internal static class FrontendLinkPrinter
{
    public static void Print(FrontendApiLinkInventory links, TextWriter output)
    {
        var linked = links.Links.Count(l => l.Status == ApiLinkStatus.Linked);
        output.WriteLine($"HTTP calls: {links.Links.Count}; linked {linked} " +
                         $"({links.Links.Count(l => l.Confidence == ApiLinkConfidence.High)} high, {links.Links.Count(l => l.Confidence == ApiLinkConfidence.Medium)} medium)");
        output.WriteLine();
        TextTable.Write(output, ["Caller", "Method", "Path", "Endpoint", "Status", "Notes"],
            links.Links.Select(l => new[]
            {
                l.From[(l.From.IndexOf('#', StringComparison.Ordinal) + 1)..], l.HttpMethod ?? "?", l.Path ?? l.Url, l.EndpointId ?? "-",
                l.Status == ApiLinkStatus.Linked ? $"Linked ({l.Confidence})" : l.Status.ToString(), string.Join("; ", l.Reasons),
            }).ToList());

        output.WriteLine();
        output.WriteLine($"Diagnostics: {links.Diagnostics.Count}");
        foreach (var d in links.Diagnostics)
        {
            var where = d.Location is null ? "" : $" at {d.Location.Path}:{d.Location.StartLine}";
            output.WriteLine($"  {d.Severity,-7} {d.Code}{where}: {d.Message}");
        }
    }
}
