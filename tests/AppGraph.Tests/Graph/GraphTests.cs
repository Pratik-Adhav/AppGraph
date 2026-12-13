using AppGraph.Core.Code;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Graph;
using AppGraph.Graph;
using AppGraph.Tests.Discovery;
using AppGraph.Tests.Links;
using Microsoft.Data.Sqlite;

namespace AppGraph.Tests.Graph;

internal static class GraphTestSupport
{
    public static string Serialize(CodeGraph g) => System.Text.Json.JsonSerializer.Serialize(new { g.Nodes, g.Edges, g.Diagnostics });

    public static string TempDatabase() => Path.Combine(Path.GetTempPath(), $"appgraph-test-{Guid.NewGuid():N}.db");

    public static void Delete(string path)
    {
        SqliteConnection.ClearAllPools();
        File.Delete(path);
    }

    public static readonly DateTimeOffset Started = new(2026, 11, 9, 10, 0, 0, TimeSpan.Zero);
}

/// <summary>Stage 4 on the code-only SampleShop graph (no database needed).</summary>
[Collection(DiscoveryCollection.Name)]
public class CodeGraphTests(DiscoveryFixture fixture)
{
    private CodeGraph Build()
        => GraphBuilder.Build(new GraphInputs(fixture.SampleShop, new CodeAnalysisResult(fixture.SampleShopTypes, fixture.SampleShopRelationships), fixture.SampleShopApi));

    [Fact]
    public void Node_and_edge_counts_per_type()
    {
        var graph = Build();
        Assert.Equal(
            ["Class 16", "Controller 3", "Endpoint 8", "Interface 7", "Method 104", "Namespace 10", "Package 7", "Project 5", "Repository 5", "Service 4"],
            graph.NodeCounts.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.Equal(
            ["BINDS_TO 6", "CALLS 65", "CONTAINS 149", "DEPENDS_ON 3", "EXPOSES 8", "IMPLEMENTS 16", "INHERITS 4", "REFERENCES 7", "USES 46"],
            graph.EdgeCounts.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.Equal((169, 304), (graph.Nodes.Count, graph.Edges.Count));
    }

    [Fact]
    public void Validation_finds_no_duplicates_or_dangling_edges()
        => Assert.DoesNotContain(Build().Diagnostics, d => d.Layer == "Graph");

    [Fact]
    public void Node_counts_reconcile_with_the_inventories()
    {
        var graph = Build();
        string[] typeNodes = [NodeTypes.Class, NodeTypes.Interface, NodeTypes.Controller, NodeTypes.Service, NodeTypes.Repository];
        Assert.Equal(fixture.SampleShopTypes.Types.Count, graph.Nodes.Count(n => typeNodes.Contains(n.Type)));
        Assert.Equal(
            fixture.SampleShopTypes.Members.Count + fixture.SampleShopRelationships.Calls.Where(c => c.TargetKind == Core.Relationships.CallTargetKind.SynthesizedMember).Select(c => c.TargetMemberId).Distinct().Count(),
            graph.Nodes.Count(n => n.Type == NodeTypes.Method));
        Assert.Equal(fixture.SampleShopApi.Endpoints.Count, graph.Nodes.Count(n => n.Type == NodeTypes.Endpoint));
        Assert.Equal(fixture.SampleShopRelationships.Calls.Count(c => c.TargetKind != Core.Relationships.CallTargetKind.External), graph.Edges.Count(e => e.Type == EdgeTypes.Calls));
    }

    [Fact]
    public void Roles_become_node_types_and_externals_stay_in_metadata()
    {
        var graph = Build();
        Node(graph, "type:src/SampleShop.Data/SampleShop.Data.csproj|SampleShop.Data.ProductRepository", NodeTypes.Repository);
        Node(graph, "type:src/SampleShop.Services/SampleShop.Services.csproj|SampleShop.Services.IProductService", NodeTypes.Interface);
        Node(graph, "type:src/SampleShop.Api/SampleShop.Api.csproj|SampleShop.Api.Controllers.StatusController", NodeTypes.Controller);
        Node(graph, "type:src/SampleShop.Data/SampleShop.Data.csproj|SampleShop.Data.RepositoryBase", NodeTypes.Class);
        Assert.Contains("\"evidence\":\"calls Dapper", Node(graph, "type:src/SampleShop.Data/SampleShop.Data.csproj|SampleShop.Data.ProductRepository", NodeTypes.Repository).MetadataJson);
        Assert.Contains("M:Dapper.SqlMapper.QueryAsync``1",
            Node(graph, "member:src/SampleShop.Data/SampleShop.Data.csproj|M:SampleShop.Data.ProductRepository.GetAllAsync", NodeTypes.Method).MetadataJson);
        Assert.DoesNotContain(graph.Nodes, n => n.Id.Contains("Dapper.SqlMapper")); // externals are not nodes
    }

    [Fact]
    public void Graph_round_trips_through_sqlite_unchanged()
    {
        var graph = Build();
        var path = GraphTestSupport.TempDatabase();
        try
        {
            long scanId;
            using (var store = GraphStore.Open(path))
                scanId = store.WriteScan(graph, fixture.SampleShop.SolutionPath, null, GraphTestSupport.Started, GraphTestSupport.Started.AddSeconds(5));
            using (var store = GraphStore.Open(path))
            {
                Assert.Equal(GraphTestSupport.Serialize(graph), GraphTestSupport.Serialize(store.ReadScan(scanId)));
                var scan = store.Scan(scanId)!;
                Assert.Equal((fixture.SampleShop.SolutionPath, (string?)null, GraphStore.SchemaVersion, GraphStore.Stats(graph)),
                    (scan.SolutionPath, scan.DatabaseName, scan.SchemaVersion, scan.StatsJson));
            }
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    [Fact]
    public void Each_scan_is_a_new_version_and_earlier_scans_are_untouched()
    {
        var first = Build();
        var second = Build();
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using var store = GraphStore.Open(path);
            var a = store.WriteScan(first, "s.sln", null, GraphTestSupport.Started, GraphTestSupport.Started);
            var b = store.WriteScan(second, "s.sln", null, GraphTestSupport.Started.AddHours(1), GraphTestSupport.Started.AddHours(1));

            Assert.Equal([1L, 2L], store.AllScans().Select(s => s.Id));
            Assert.Equal(b, store.LatestScan()!.Id);
            Assert.Equal(GraphTestSupport.Serialize(store.ReadScan(a)), GraphTestSupport.Serialize(store.ReadScan(b))); // stable IDs: identical graphs
            Assert.Equal(GraphTestSupport.Serialize(first), GraphTestSupport.Serialize(store.ReadScan(a)));
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    private static GraphNode Node(CodeGraph graph, string id, string type)
    {
        var node = Assert.Single(graph.Nodes, n => n.Id == id);
        Assert.Equal(type, node.Type);
        return node;
    }
}

/// <summary>Stage 4 on the full SampleShop graph (code + SampleShopDb). Skipped without APPGRAPH_SQL_PASSWORD.</summary>
[Collection(LinkCollection.Name)]
public class FullGraphTests(LinkFixture fixture)
{
    private CodeGraph Build()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
        return GraphBuilder.Build(fixture.GraphInputs);
    }

    [SkippableFact]
    public void Node_and_edge_counts_per_type()
    {
        var graph = Build();
        Assert.Equal(
            ["Class 16", "Column 43", "Controller 3", "Endpoint 8", "Function 2", "Interface 7", "Method 104", "Namespace 10", "Package 7",
             "Project 5", "Repository 5", "Service 4", "StoredProcedure 9", "Table 6", "View 2"],
            graph.NodeCounts.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.Equal(
            ["BINDS_TO 6", "CALLS 67", "CONTAINS 192", "DEPENDS_ON 3", "EXECUTES 4", "EXPOSES 8", "IMPLEMENTS 16", "INHERITS 4", "MAPS_TO 3",
             "READS 87", "REFERENCES 15", "USES 46", "WRITES 30"],
            graph.EdgeCounts.Select(kv => $"{kv.Key} {kv.Value}"));
        Assert.Equal(231, graph.Nodes.Count);
        Assert.Equal(481, graph.Edges.Count);
    }

    [SkippableFact]
    public void Validation_is_clean_and_layer_diagnostics_are_carried()
    {
        var graph = Build();
        Assert.DoesNotContain(graph.Diagnostics, d => d.Layer == "Graph");
        Assert.Equal(["CodeAnalysis/CODE010", "Links/LINK001", "Links/LINK001", "SqlModules/SQL002"],
            graph.Diagnostics.Select(d => $"{d.Layer}/{d.Code}").Order(StringComparer.Ordinal));
    }

    [SkippableFact]
    public void Cross_layer_edges_connect_endpoint_to_column()
    {
        var graph = Build();
        bool Edge(string source, string type, string target) => graph.Edges.Any(e => e.SourceId == source && e.Type == type && e.TargetId == target);

        // POST /api/orders → OrdersController.Place → IOrderService.PlaceOrderAsync; OrderRepository.CreateAsync EXECUTES
        // dbo.usp_CreateOrder, which WRITES dbo.Products.StockQuantity.
        const string api = "src/SampleShop.Api/SampleShop.Api.csproj|", services = "src/SampleShop.Services/SampleShop.Services.csproj|", data = "src/SampleShop.Data/SampleShop.Data.csproj|";
        Assert.True(Edge($"member:{api}M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)", EdgeTypes.Exposes, "endpoint:POST /api/orders"));
        Assert.True(Edge($"member:{api}M:SampleShop.Api.Controllers.OrdersController.Place(SampleShop.Api.Controllers.PlaceOrderRequest)", EdgeTypes.Calls, $"member:{services}M:SampleShop.Services.IOrderService.PlaceOrderAsync(System.Int32,System.Int32,System.Int32)"));
        Assert.True(Edge($"member:{data}M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal)", EdgeTypes.Executes, "proc:dbo.usp_CreateOrder"));
        Assert.True(Edge("proc:dbo.usp_CreateOrder", EdgeTypes.Writes, "column:dbo.Products.StockQuantity"));
        Assert.True(Edge("table:dbo.OrderLines", EdgeTypes.References, "table:dbo.Orders")); // foreign key
    }

    [SkippableFact]
    public void Convention_based_ef_mappings_have_medium_confidence()
    {
        var graph = Build();
        Assert.Equal(
            ["Category medium", "Customer high", "OrderAuditEntry high"],
            graph.Edges.Where(e => e.Type == EdgeTypes.MapsTo).Select(e => $"{e.SourceId[(e.SourceId.LastIndexOf('.') + 1)..]} {e.Confidence}"));
    }

    [SkippableFact]
    public void Full_graph_round_trips_through_sqlite_unchanged()
    {
        var graph = Build();
        var path = GraphTestSupport.TempDatabase();
        try
        {
            long scanId;
            using (var store = GraphStore.Open(path))
                scanId = store.WriteScan(graph, "SampleShop.sln", "SampleShopDb", GraphTestSupport.Started, GraphTestSupport.Started);
            using (var store = GraphStore.Open(path))
                Assert.Equal(GraphTestSupport.Serialize(graph), GraphTestSupport.Serialize(store.ReadScan(scanId)));
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }
}

/// <summary>Validation and schema behaviour on small synthetic graphs.</summary>
public class GraphValidationTests
{
    private static GraphNode N(string id) => new(id, NodeTypes.Class, id, null, null, null, "{}");

    private static GraphEdge E(string s, string t, string key = "") => new(s, t, EdgeTypes.Uses, key, Confidence.High, "{}");

    [Fact]
    public void Duplicates_and_dangling_edges_are_reported_and_not_written()
    {
        var graph = GraphBuilder.Validate(
            [N("b"), N("a"), N("a") with { Type = NodeTypes.Interface }],
            [E("a", "b"), E("a", "b"), E("a", "b", "other"), E("a", "missing"), E("ghost", "b")],
            []);

        Assert.Equal(["a", "b"], graph.Nodes.Select(n => n.Id));
        Assert.Equal(NodeTypes.Class, graph.Nodes[0].Type); // first kept
        Assert.Equal(["a->b:", "a->b:other"], graph.Edges.Select(e => $"{e.SourceId}->{e.TargetId}:{e.Key}"));
        Assert.Equal(
            [DiagnosticCodes.DuplicateNode, DiagnosticCodes.DuplicateEdge, DiagnosticCodes.DanglingEdge, DiagnosticCodes.DanglingEdge],
            graph.Diagnostics.Select(d => d.Code));
        Assert.All(graph.Diagnostics, d => Assert.Equal(("Graph", "Error"), (d.Layer, d.Severity)));
    }

    [Fact]
    public void The_database_itself_refuses_dangling_edges_and_rolls_back_the_scan()
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using var store = GraphStore.Open(path);
            var bypassingValidation = new CodeGraph([N("a")], [E("a", "missing")], []);

            Assert.Throws<SqliteException>(() => store.WriteScan(bypassingValidation, "s.sln", null, GraphTestSupport.Started, GraphTestSupport.Started));
            Assert.Empty(store.AllScans()); // the whole scan was rolled back
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }

    [Fact]
    public void Schema_has_the_documented_tables_indexes_and_view()
    {
        var path = GraphTestSupport.TempDatabase();
        try
        {
            using var store = GraphStore.Open(path);
            Assert.Equal(
            [
                "index:ix_diagnostics_layer", "index:ix_edges_target", "index:ix_edges_type", "index:ix_nodes_name", "index:ix_nodes_type",
                "table:diagnostics", "table:edges", "table:nodes", "table:scans", "table:schema_info", "view:latest_scan",
            ], store.SchemaObjects());
        }
        finally
        {
            GraphTestSupport.Delete(path);
        }
    }
}
