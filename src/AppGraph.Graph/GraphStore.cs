using System.Text.Json;
using AppGraph.Core.Graph;
using Microsoft.Data.Sqlite;

namespace AppGraph.Graph;

/// <summary>Metadata of one scan.</summary>
/// <param name="StatsJson">Node/edge counts per type and diagnostic counts per layer and severity.</param>
/// <param name="FrontendPath">The Angular workspace analyzed with the solution (schema v2); null when none.</param>
/// <param name="FrontendConfiguration">The build configuration whose URLs linked frontend calls to endpoints.</param>
public sealed record ScanRecord(long Id, string StartedAt, string? CompletedAt, string SolutionPath, string? DatabaseName, int SchemaVersion, string StatsJson,
    string? FrontendPath = null, string? FrontendConfiguration = null);

/// <summary>
/// SQLite persistence for graphs. Every scan is <b>versioned</b>: it writes a complete graph under a new scan ID and never
/// modifies earlier scans, so scans can be compared and every diagnostic stays tied to the graph it describes. The
/// <c>latest_scan</c> view gives the newest scan; deleting a scan cascades to its nodes, edges and diagnostics.
/// </summary>
/// <remarks>
/// Schema (see the Stage 4 notes in fixtures/SampleShop/EXPECTED.md):
/// <list type="bullet">
/// <item>nodes: PRIMARY KEY (scan_id, id), WITHOUT ROWID (clustered by node ID); indexes (scan_id, type), (scan_id, name).</item>
/// <item>edges: PRIMARY KEY (scan_id, source_id, type, target_id, edge_key), WITHOUT ROWID: forward traversal is a prefix
/// range scan; index (scan_id, target_id, type) for reverse traversal ("who calls / writes X"); index (scan_id, type).
/// Both endpoints are foreign keys into nodes, so SQLite itself refuses dangling edges.</item>
/// <item>diagnostics: PRIMARY KEY (scan_id, seq); index (scan_id, layer, severity).</item>
/// </list>
/// </remarks>
public sealed class GraphStore : IDisposable
{
    /// <summary>2: scans record the frontend workspace and build configuration. Version 1 databases are migrated on open.</summary>
    public const int SchemaVersion = 2;

    private readonly SqliteConnection _connection;

    private GraphStore(SqliteConnection connection) => _connection = connection;

    /// <summary>Opens (creating if needed) the database at <paramref name="path"/> and ensures the schema.</summary>
    public static GraphStore Open(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false }.ConnectionString);
        connection.Open();
        var store = new GraphStore(connection);
        store.EnsureSchema();
        return store;
    }

    private void EnsureSchema()
    {
        Execute("""
            CREATE TABLE IF NOT EXISTS schema_info (version INTEGER NOT NULL);

            CREATE TABLE IF NOT EXISTS scans (
                id             INTEGER PRIMARY KEY,
                started_at     TEXT    NOT NULL,
                completed_at   TEXT,
                solution_path  TEXT    NOT NULL,
                db_name        TEXT,
                schema_version INTEGER NOT NULL,
                stats_json     TEXT    NOT NULL,
                frontend_path          TEXT,
                frontend_configuration TEXT
            );

            CREATE TABLE IF NOT EXISTS nodes (
                scan_id       INTEGER NOT NULL REFERENCES scans (id) ON DELETE CASCADE,
                id            TEXT    NOT NULL,
                type          TEXT    NOT NULL,
                name          TEXT    NOT NULL,
                project_id    TEXT,
                file          TEXT,
                line          INTEGER,
                metadata_json TEXT    NOT NULL,
                PRIMARY KEY (scan_id, id)
            ) WITHOUT ROWID;
            CREATE INDEX IF NOT EXISTS ix_nodes_type ON nodes (scan_id, type);
            CREATE INDEX IF NOT EXISTS ix_nodes_name ON nodes (scan_id, name);

            CREATE TABLE IF NOT EXISTS edges (
                scan_id       INTEGER NOT NULL,
                source_id     TEXT    NOT NULL,
                target_id     TEXT    NOT NULL,
                type          TEXT    NOT NULL,
                edge_key      TEXT    NOT NULL DEFAULT '',
                confidence    TEXT    NOT NULL CHECK (confidence IN ('high', 'medium', 'low')),
                metadata_json TEXT    NOT NULL,
                PRIMARY KEY (scan_id, source_id, type, target_id, edge_key),
                FOREIGN KEY (scan_id, source_id) REFERENCES nodes (scan_id, id) ON DELETE CASCADE,
                FOREIGN KEY (scan_id, target_id) REFERENCES nodes (scan_id, id) ON DELETE CASCADE
            ) WITHOUT ROWID;
            CREATE INDEX IF NOT EXISTS ix_edges_target ON edges (scan_id, target_id, type);
            CREATE INDEX IF NOT EXISTS ix_edges_type   ON edges (scan_id, type);

            CREATE TABLE IF NOT EXISTS diagnostics (
                scan_id    INTEGER NOT NULL REFERENCES scans (id) ON DELETE CASCADE,
                seq        INTEGER NOT NULL,
                layer      TEXT    NOT NULL,
                severity   TEXT    NOT NULL,
                code       TEXT    NOT NULL,
                message    TEXT    NOT NULL,
                project_id TEXT,
                location   TEXT,
                PRIMARY KEY (scan_id, seq)
            );
            CREATE INDEX IF NOT EXISTS ix_diagnostics_layer ON diagnostics (scan_id, layer, severity);

            CREATE VIEW IF NOT EXISTS latest_scan AS SELECT * FROM scans ORDER BY id DESC LIMIT 1;
            """);

        using var command = _connection.CreateCommand();
        command.CommandText = "SELECT version FROM schema_info";
        var version = command.ExecuteScalar();
        if (version is null)
        {
            Execute($"INSERT INTO schema_info (version) VALUES ({SchemaVersion})");
            return;
        }
        var found = Convert.ToInt32(version, System.Globalization.CultureInfo.InvariantCulture);
        if (found == 1)
        {
            // v1 -> v2: the frontend columns are added; existing scans keep null (no frontend was analyzed then).
            using var migration = _connection.BeginTransaction();
            Execute("ALTER TABLE scans ADD COLUMN frontend_path TEXT", migration);
            Execute("ALTER TABLE scans ADD COLUMN frontend_configuration TEXT", migration);
            Execute("UPDATE schema_info SET version = 2", migration);
            migration.Commit();
        }
        else if (found != SchemaVersion)
        {
            throw new InvalidOperationException($"Graph database has schema version {version}; this AppGraph reads versions 1 and {SchemaVersion}.");
        }
    }

    /// <summary>Writes the graph as a new scan in one transaction and returns its scan ID.</summary>
    public long WriteScan(CodeGraph graph, string solutionPath, string? databaseName, DateTimeOffset startedAt, DateTimeOffset completedAt,
        string? frontendPath = null, string? frontendConfiguration = null)
    {
        using var transaction = _connection.BeginTransaction();

        long scanId;
        using (var scan = _connection.CreateCommand())
        {
            scan.Transaction = transaction;
            scan.CommandText = """
                INSERT INTO scans (started_at, completed_at, solution_path, db_name, schema_version, stats_json, frontend_path, frontend_configuration)
                VALUES ($started, $completed, $solution, $db, $version, $stats, $frontend, $configuration);
                SELECT last_insert_rowid();
                """;
            scan.Parameters.AddWithValue("$started", startedAt.UtcDateTime.ToString("O"));
            scan.Parameters.AddWithValue("$completed", completedAt.UtcDateTime.ToString("O"));
            scan.Parameters.AddWithValue("$solution", solutionPath);
            scan.Parameters.AddWithValue("$db", (object?)databaseName ?? DBNull.Value);
            scan.Parameters.AddWithValue("$version", SchemaVersion);
            scan.Parameters.AddWithValue("$stats", Stats(graph));
            scan.Parameters.AddWithValue("$frontend", (object?)frontendPath ?? DBNull.Value);
            scan.Parameters.AddWithValue("$configuration", (object?)frontendConfiguration ?? DBNull.Value);
            scanId = (long)scan.ExecuteScalar()!;
        }

        using (var insert = _connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO nodes (scan_id, id, type, name, project_id, file, line, metadata_json)
                VALUES ($scan, $id, $type, $name, $project, $file, $line, $metadata)
                """;
            var p = Parameters(insert, "$scan", "$id", "$type", "$name", "$project", "$file", "$line", "$metadata");
            foreach (var n in graph.Nodes)
                Run(insert, p, scanId, n.Id, n.Type, n.Name, n.ProjectId, n.File, n.Line, n.MetadataJson);
        }

        using (var insert = _connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO edges (scan_id, source_id, target_id, type, edge_key, confidence, metadata_json)
                VALUES ($scan, $source, $target, $type, $key, $confidence, $metadata)
                """;
            var p = Parameters(insert, "$scan", "$source", "$target", "$type", "$key", "$confidence", "$metadata");
            foreach (var e in graph.Edges)
                Run(insert, p, scanId, e.SourceId, e.TargetId, e.Type, e.Key, e.Confidence, e.MetadataJson);
        }

        using (var insert = _connection.CreateCommand())
        {
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO diagnostics (scan_id, seq, layer, severity, code, message, project_id, location)
                VALUES ($scan, $seq, $layer, $severity, $code, $message, $project, $location)
                """;
            var p = Parameters(insert, "$scan", "$seq", "$layer", "$severity", "$code", "$message", "$project", "$location");
            var seq = 0;
            foreach (var d in graph.Diagnostics)
                Run(insert, p, scanId, seq++, d.Layer, d.Severity, d.Code, d.Message, d.ProjectId, d.Location);
        }

        transaction.Commit();
        return scanId;
    }

    public ScanRecord? Scan(long scanId) => Scans($"WHERE id = {scanId}").SingleOrDefault();

    public ScanRecord? LatestScan() => Scans("ORDER BY id DESC LIMIT 1").SingleOrDefault();

    public IReadOnlyList<ScanRecord> AllScans() => Scans("ORDER BY id");

    /// <summary>Reads one scan's graph back, in the same deterministic order as <see cref="GraphBuilder"/> produces.</summary>
    public CodeGraph ReadScan(long scanId)
    {
        var nodes = Query($"SELECT id, type, name, project_id, file, line, metadata_json FROM nodes WHERE scan_id = {scanId}",
            r => new GraphNode(r.GetString(0), r.GetString(1), r.GetString(2), NullableString(r, 3), NullableString(r, 4),
                r.IsDBNull(5) ? null : r.GetInt32(5), r.GetString(6)));
        var edges = Query($"SELECT source_id, target_id, type, edge_key, confidence, metadata_json FROM edges WHERE scan_id = {scanId}",
            r => new GraphEdge(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetString(4), r.GetString(5)));
        var diagnostics = Query($"SELECT layer, severity, code, message, project_id, location FROM diagnostics WHERE scan_id = {scanId} ORDER BY seq",
            r => new GraphDiagnostic(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), NullableString(r, 4), NullableString(r, 5)));

        return new CodeGraph(
            nodes.OrderBy(n => n.Id, StringComparer.Ordinal).ToList(),
            edges.OrderBy(e => e.SourceId, StringComparer.Ordinal).ThenBy(e => e.Type, StringComparer.Ordinal)
                .ThenBy(e => e.TargetId, StringComparer.Ordinal).ThenBy(e => e.Key, StringComparer.Ordinal).ToList(),
            diagnostics);
    }

    /// <summary>Counts per node type, edge type, and diagnostics per layer/severity (canonical JSON).</summary>
    public static string Stats(CodeGraph graph) => JsonSerializer.Serialize(new
    {
        nodes = graph.Nodes.Count,
        edges = graph.Edges.Count,
        nodeTypes = graph.NodeCounts,
        edgeTypes = graph.EdgeCounts,
        diagnostics = graph.Diagnostics.GroupBy(d => $"{d.Layer}/{d.Severity}").OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count()),
    }, GraphBuilder.Json);

    internal IReadOnlyList<string> SchemaObjects()
        => Query("SELECT type || ':' || name FROM sqlite_master WHERE name NOT LIKE 'sqlite_%' ORDER BY type, name", r => r.GetString(0));

    public void Dispose() => _connection.Dispose();

    // ------------------------------------------------------------------ helpers

    private IReadOnlyList<ScanRecord> Scans(string clause)
        => Query($"SELECT id, started_at, completed_at, solution_path, db_name, schema_version, stats_json, frontend_path, frontend_configuration FROM scans {clause}",
            r => new ScanRecord(r.GetInt64(0), r.GetString(1), NullableString(r, 2), r.GetString(3), NullableString(r, 4), r.GetInt32(5), r.GetString(6),
                NullableString(r, 7), NullableString(r, 8)));

    private List<T> Query<T>(string sql, Func<SqliteDataReader, T> map)
    {
        using var command = _connection.CreateCommand();
        command.CommandText = sql;
        using var reader = command.ExecuteReader();
        var result = new List<T>();
        while (reader.Read())
            result.Add(map(reader));
        return result;
    }

    private void Execute(string sql, SqliteTransaction? transaction = null)
    {
        using var command = _connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.ExecuteNonQuery();
    }

    private static SqliteParameter[] Parameters(SqliteCommand command, params string[] names)
    {
        var parameters = names.Select(n => command.Parameters.Add(n, SqliteType.Text)).ToArray();
        command.Prepare();
        return parameters;
    }

    private static void Run(SqliteCommand command, SqliteParameter[] parameters, params object?[] values)
    {
        for (var i = 0; i < parameters.Length; i++)
        {
            parameters[i].SqliteType = values[i] is long or int ? SqliteType.Integer : SqliteType.Text;
            parameters[i].Value = values[i] ?? DBNull.Value;
        }
        command.ExecuteNonQuery();
    }

    private static string? NullableString(SqliteDataReader r, int ordinal) => r.IsDBNull(ordinal) ? null : r.GetString(ordinal);
}
