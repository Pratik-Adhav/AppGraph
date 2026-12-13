using System.Text.Json;
using AppGraph.Core.Graph;

namespace AppGraph.Query;

/// <summary>
/// Resolves a user-supplied name or ID to a node. Each node is known by several aliases: its full ID, its ID without the kind
/// prefix, its name, its label (<c>OrderService.PlaceOrderAsync(int, int, int)</c>), its label without parameters
/// (<c>OrderService.PlaceOrderAsync</c>) and its simple name (<c>PlaceOrderAsync</c>).
/// </summary>
/// <remarks>
/// Matches are ranked: exact ID &gt; exact alias &gt; case-insensitive alias &gt; alias ending with ".query" &gt; prefix &gt;
/// substring &gt; fuzzy (all query characters in order, names only, not IDs). Only the best-ranked group counts: one node there is a unique match,
/// several are reported as candidates for the caller to disambiguate (no guessing). An optional node-type filter narrows first.
/// </remarks>
public sealed class NodeLookup
{
    private readonly GraphIndex _index;
    private readonly List<(string NodeId, string[] Aliases)> _aliases;

    public NodeLookup(GraphIndex index)
    {
        _index = index;
        _aliases = index.Nodes.Values.OrderBy(n => n.Id, StringComparer.Ordinal).Select(n => (n.Id, Aliases(n))).ToList();
    }

    /// <param name="nodeTypes">Only nodes of these types are considered; null or empty = all.</param>
    public LookupResult Resolve(string query, IReadOnlyCollection<string>? nodeTypes = null, int maxCandidates = 20)
    {
        query = query.Trim();
        var pool = _aliases.Where(a => nodeTypes is null || nodeTypes.Count == 0
                                       || nodeTypes.Contains(_index.Node(a.NodeId).Type, StringComparer.OrdinalIgnoreCase)).ToList();

        foreach (var kind in Enum.GetValues<MatchKind>())
        {
            var matches = pool.Where(a => Matches(kind, a, query)).Select(a => a.NodeId).Distinct().ToList();
            if (matches.Count == 0)
                continue;
            var candidates = matches.Take(maxCandidates)
                .Select(id => new LookupCandidate(id, _index.Node(id).Type, _index.Label(id), kind)).ToList();
            return new LookupResult(matches.Count == 1 ? matches[0] : null, candidates);
        }

        return new LookupResult(null, []);
    }

    private static bool Matches(MatchKind kind, (string NodeId, string[] Aliases) entry, string query) => kind switch
    {
        MatchKind.Id => entry.NodeId == query,
        MatchKind.ExactName => entry.Aliases.Any(a => a == query),
        MatchKind.CaseInsensitiveName => entry.Aliases.Any(a => string.Equals(a, query, StringComparison.OrdinalIgnoreCase)),
        MatchKind.QualifiedSuffix => entry.Aliases.Any(a => a.EndsWith("." + query, StringComparison.OrdinalIgnoreCase)
                                                           || a.EndsWith("|" + query, StringComparison.OrdinalIgnoreCase)),
        MatchKind.Prefix => entry.Aliases.Any(a => a.StartsWith(query, StringComparison.OrdinalIgnoreCase)),
        MatchKind.Substring => entry.Aliases.Any(a => a.Contains(query, StringComparison.OrdinalIgnoreCase)),
        // Fuzzy only over names: full IDs contain paths and namespaces that would match almost any short query.
        _ => entry.Aliases.Skip(2).Any(a => IsSubsequence(query, a)),
    };

    private static bool IsSubsequence(string query, string text)
    {
        var i = 0;
        foreach (var ch in text)
        {
            if (i < query.Length && char.ToUpperInvariant(ch) == char.ToUpperInvariant(query[i]))
                i++;
        }
        return i == query.Length && query.Length > 0;
    }

    private string[] Aliases(GraphNode node)
    {
        var colon = node.Id.IndexOf(':');
        var label = _index.Label(node.Id);
        var aliases = new List<string> { node.Id, colon >= 0 ? node.Id[(colon + 1)..] : node.Id, node.Name, label };
        var paren = label.IndexOf('(');
        if (paren > 0)
            aliases.Add(label[..paren]);
        if (node.Type == NodeTypes.Method)
        {
            using var doc = JsonDocument.Parse(node.MetadataJson);
            if (doc.RootElement.TryGetProperty("name", out var name) && name.GetString() is { } simple)
                aliases.Add(simple);
        }
        else if (GraphIndex.IsTypeNode(node))
        {
            var generic = node.Name.IndexOf('<');
            aliases.Add(generic > 0 ? node.Name[..generic] : node.Name);
        }
        return aliases.Distinct(StringComparer.Ordinal).ToArray();
    }
}
