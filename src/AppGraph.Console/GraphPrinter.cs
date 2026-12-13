using AppGraph.Core.Graph;

namespace AppGraph.ConsoleHost;

internal static class GraphPrinter
{
    public static void Print(CodeGraph graph, TextWriter output)
    {
        TextTable.Write(output, ["Node type", "Count"],
            graph.NodeCounts.Select(kv => new[] { kv.Key, kv.Value.ToString() }).Append(["TOTAL", graph.Nodes.Count.ToString()]).ToList());
        output.WriteLine();
        TextTable.Write(output, ["Edge type", "Count"],
            graph.EdgeCounts.Select(kv => new[] { kv.Key, kv.Value.ToString() }).Append(["TOTAL", graph.Edges.Count.ToString()]).ToList());

        var validation = graph.Diagnostics.Where(d => d.Layer == "Graph").ToList();
        output.WriteLine();
        output.WriteLine($"Validation: {(validation.Count == 0 ? "no duplicate nodes, no dangling edges" : $"{validation.Count} problem(s)")}");
        foreach (var d in validation)
            output.WriteLine($"  {d.Severity,-7} {d.Code}: {d.Message}");
        output.WriteLine($"Diagnostics carried into the graph: {graph.Diagnostics.Count}");
    }
}
