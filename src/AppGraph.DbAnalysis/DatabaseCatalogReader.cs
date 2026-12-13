using System.Data;
using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using Microsoft.Data.SqlClient;

namespace AppGraph.DbAnalysis;

/// <summary>
/// Layer 3a: reads SQL Server metadata from the system catalog views.
/// </summary>
/// <remarks>
/// <para><b>Read-only, three ways.</b> (1) The only SQL sent is the constant SELECTs below, against catalog views; nothing is
/// ever executed with CommandType.StoredProcedure or EXEC, and no user objects are queried. (2) Every query runs inside one
/// transaction that is always rolled back. (3) The intended login (appgraph_reader, see fixtures/SampleShop/db) holds only
/// CONNECT and VIEW DEFINITION, so the server itself refuses data reads, writes and execution. ApplicationIntent=ReadOnly
/// is set as well (it routes to readable secondaries in availability groups).</para>
/// <para><b>Scope.</b> User objects only (is_ms_shipped = 0). Tables (U), views (V), procedures (P), functions (FN, IF, TF, FS, FT).
/// object_ids are used only to join rows and never leave this class, because they change between deploys.</para>
/// <para><b>Failures</b> become diagnostics: a connection failure yields an empty inventory with DB001; a failing query yields
/// DB002 and the inventory is built from what could be read.</para>
/// </remarks>
public static class DatabaseCatalogReader
{
    public static async Task<DatabaseInventory> ReadAsync(string connectionString, CancellationToken cancellationToken = default)
    {
        var builder = new SqlConnectionStringBuilder(connectionString)
        {
            ApplicationIntent = ApplicationIntent.ReadOnly,
            ApplicationName = "AppGraph",
        };
        var diagnostics = new List<AnalysisDiagnostic>();
        var database = builder.InitialCatalog;

        await using var connection = new SqlConnection(builder.ConnectionString);
        try
        {
            await connection.OpenAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is SqlException or InvalidOperationException)
        {
            diagnostics.Add(Error(DiagnosticCodes.DatabaseConnectionFailed,
                $"Could not connect to '{builder.DataSource}' / '{database}' as '{builder.UserID}': {ex.Message}"));
            return new DatabaseInventory(database, [], [], [], [], [], [], [], diagnostics);
        }

        database = connection.Database;
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            var reader = new Reader(connection, transaction, diagnostics);
            return await reader.ReadAllAsync(database, cancellationToken);
        }
        finally
        {
            await transaction.RollbackAsync(CancellationToken.None);
        }
    }

    private static AnalysisDiagnostic Error(string code, string message)
        => new(DiagnosticSeverity.Error, code, DiagnosticSource.Database, message);

    // ------------------------------------------------------------------ queries (constants; read-only catalog views)

    private const string SchemasSql = """
        SELECT s.name
        FROM sys.schemas AS s
        WHERE s.name NOT IN (N'sys', N'INFORMATION_SCHEMA', N'guest')
          AND s.schema_id < 16384 -- 16384..16399 are the fixed database-role schemas (db_owner, ...)
        """;

    private const string ObjectsSql = """
        SELECT o.object_id, s.name AS schema_name, o.name, RTRIM(o.type) AS type
        FROM sys.objects AS o
        JOIN sys.schemas AS s ON s.schema_id = o.schema_id
        WHERE o.is_ms_shipped = 0 AND o.type IN ('U', 'V', 'P', 'FN', 'IF', 'TF', 'FS', 'FT')
        """;

    private const string ColumnsSql = """
        SELECT c.object_id, c.column_id, c.name, t.name AS type_name, ts.name AS type_schema, t.is_user_defined,
               c.max_length, c.precision, c.scale, c.is_nullable,
               CAST(ic.seed_value AS bigint) AS seed_value, CAST(ic.increment_value AS bigint) AS increment_value,
               cc.definition AS computed_definition, ISNULL(cc.is_persisted, 0) AS is_persisted,
               dc.definition AS default_definition, dc.name AS default_name
        FROM sys.columns AS c
        JOIN sys.objects AS o ON o.object_id = c.object_id
        JOIN sys.types AS t ON t.user_type_id = c.user_type_id
        JOIN sys.schemas AS ts ON ts.schema_id = t.schema_id
        LEFT JOIN sys.identity_columns AS ic ON ic.object_id = c.object_id AND ic.column_id = c.column_id
        LEFT JOIN sys.computed_columns AS cc ON cc.object_id = c.object_id AND cc.column_id = c.column_id
        LEFT JOIN sys.default_constraints AS dc ON dc.parent_object_id = c.object_id AND dc.parent_column_id = c.column_id
        WHERE o.is_ms_shipped = 0 AND o.type IN ('U', 'V', 'IF', 'TF', 'FT')
        """;

    private const string KeyConstraintsSql = """
        SELECT kc.parent_object_id, kc.name, RTRIM(kc.type) AS type, kc.is_system_named, i.type_desc AS index_type,
               ic.key_ordinal, col.name AS column_name
        FROM sys.key_constraints AS kc
        JOIN sys.objects AS o ON o.object_id = kc.parent_object_id AND o.type = 'U' AND o.is_ms_shipped = 0
        JOIN sys.indexes AS i ON i.object_id = kc.parent_object_id AND i.index_id = kc.unique_index_id
        JOIN sys.index_columns AS ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.key_ordinal > 0
        JOIN sys.columns AS col ON col.object_id = ic.object_id AND col.column_id = ic.column_id
        """;

    private const string ForeignKeysSql = """
        SELECT fk.object_id, s.name AS schema_name, fk.name, fk.is_system_named, fk.parent_object_id, fk.referenced_object_id,
               fk.delete_referential_action_desc, fk.update_referential_action_desc, fk.is_disabled, fk.is_not_trusted
        FROM sys.foreign_keys AS fk
        JOIN sys.schemas AS s ON s.schema_id = fk.schema_id
        WHERE fk.is_ms_shipped = 0
        """;

    private const string ForeignKeyColumnsSql = """
        SELECT fkc.constraint_object_id, fkc.constraint_column_id, pc.name AS from_column, rc.name AS to_column
        FROM sys.foreign_key_columns AS fkc
        JOIN sys.columns AS pc ON pc.object_id = fkc.parent_object_id AND pc.column_id = fkc.parent_column_id
        JOIN sys.columns AS rc ON rc.object_id = fkc.referenced_object_id AND rc.column_id = fkc.referenced_column_id
        """;

    private const string ModulesSql = """
        SELECT m.object_id, m.definition, m.is_schema_bound
        FROM sys.sql_modules AS m
        JOIN sys.objects AS o ON o.object_id = m.object_id
        WHERE o.is_ms_shipped = 0
        """;

    private const string ParametersSql = """
        SELECT p.object_id, p.parameter_id, p.name, t.name AS type_name, ts.name AS type_schema, t.is_user_defined,
               p.max_length, p.precision, p.scale, p.is_output, p.is_readonly
        FROM sys.parameters AS p
        JOIN sys.objects AS o ON o.object_id = p.object_id
        JOIN sys.types AS t ON t.user_type_id = p.user_type_id
        JOIN sys.schemas AS ts ON ts.schema_id = t.schema_id
        WHERE o.is_ms_shipped = 0
        """;

    // Object level: column-level detail (minor ids) is collapsed; referencing objects of any type (incl. constraints).
    // Self-references (a computed column naming its own table's columns) are dropped. SQL Server does not record
    // references to system objects (e.g. sys.sp_executesql) or anything inside dynamic SQL.
    private const string DependenciesSql = """
        SELECT DISTINCT
               rs.name AS referencing_schema, ro.name AS referencing_name,
               d.referenced_server_name, d.referenced_database_name, d.referenced_schema_name, d.referenced_entity_name,
               d.referenced_class_desc, d.is_caller_dependent, d.is_ambiguous,
               tgt_s.name AS resolved_schema, tgt.name AS resolved_name
        FROM sys.sql_expression_dependencies AS d
        JOIN sys.objects AS ro ON ro.object_id = d.referencing_id
        JOIN sys.schemas AS rs ON rs.schema_id = ro.schema_id
        LEFT JOIN sys.all_objects AS tgt ON d.referenced_class_desc = N'OBJECT_OR_COLUMN' AND tgt.object_id = d.referenced_id
        LEFT JOIN sys.schemas AS tgt_s ON tgt_s.schema_id = tgt.schema_id
        WHERE ro.is_ms_shipped = 0
          AND (d.referenced_id IS NULL OR d.referenced_id <> d.referencing_id) -- computed columns referencing their own table
        """;

    // ------------------------------------------------------------------ reading

    private sealed record ObjectRow(int ObjectId, string Schema, string Name, string Type)
    {
        public string Id => DbIds.Object(Schema, Name);
    }

    private sealed class Reader(SqlConnection connection, SqlTransaction transaction, List<AnalysisDiagnostic> diagnostics)
    {
        public async Task<DatabaseInventory> ReadAllAsync(string database, CancellationToken ct)
        {
            var schemas = await QueryAsync(SchemasSql, r => r.GetString(0), "schemas", ct);
            var objects = (await QueryAsync(ObjectsSql, r => new ObjectRow(
                    r.GetInt32("object_id"), r.GetString("schema_name"), r.GetString("name"), r.GetString("type")), "objects", ct))
                .ToDictionary(o => o.ObjectId);

            var columns = (await QueryAsync(ColumnsSql, r => (ObjectId: r.GetInt32("object_id"), ColumnId: r.GetInt32("column_id"), Row: r.ToColumnRow()), "columns", ct))
                .Where(c => objects.ContainsKey(c.ObjectId))
                .GroupBy(c => c.ObjectId)
                .ToDictionary(g => g.Key, g => g.OrderBy(c => c.ColumnId)
                    .Select((c, index) => c.Row.ToColumn(objects[g.Key].Id, index + 1)).ToList());

            var modules = (await QueryAsync(ModulesSql, r => (
                    ObjectId: r.GetInt32("object_id"),
                    Definition: r.IsDBNull("definition") ? null : r.GetString("definition"),
                    IsSchemaBound: r.GetBoolean("is_schema_bound")), "modules", ct))
                .ToDictionary(m => m.ObjectId);

            var parameters = (await QueryAsync(ParametersSql, r => (
                    ObjectId: r.GetInt32("object_id"),
                    Ordinal: r.GetInt32("parameter_id"),
                    Name: r.GetString("name"),
                    DataType: SqlTypeFormatter.Format(r.GetString("type_name"), r.GetString("type_schema"), r.GetBoolean("is_user_defined"),
                        r.GetInt16("max_length"), r.GetByte("precision"), r.GetByte("scale")),
                    IsOutput: r.GetBoolean("is_output"),
                    IsReadOnly: r.GetBoolean("is_readonly")), "parameters", ct))
                .GroupBy(p => p.ObjectId)
                .ToDictionary(g => g.Key, g => g.OrderBy(p => p.Ordinal).ToList());

            var tables = await ReadTablesAsync(objects, columns, ct);
            var foreignKeys = await ReadForeignKeysAsync(objects, ct);

            string? Definition(ObjectRow o)
            {
                var definition = modules.TryGetValue(o.ObjectId, out var m) ? m.Definition : null;
                if (definition is null)
                {
                    diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Warning, DiagnosticCodes.ModuleDefinitionUnavailable,
                        DiagnosticSource.Database,
                        $"Definition of '{o.Id}' is not available (WITH ENCRYPTION, or the login lacks VIEW DEFINITION)."));
                }
                return definition;
            }

            List<DbParameter> Parameters(ObjectRow o) => (parameters.GetValueOrDefault(o.ObjectId) ?? [])
                .Where(p => p.Ordinal > 0) // parameter_id 0 is a scalar function's return value
                .Select(p => new DbParameter(p.Name, p.Ordinal, p.DataType, p.IsOutput, p.IsReadOnly))
                .ToList();

            var views = objects.Values.Where(o => o.Type == "V")
                .Select(o => new DbView(o.Id, o.Schema, o.Name, columns.GetValueOrDefault(o.ObjectId) ?? [], Definition(o),
                    modules.TryGetValue(o.ObjectId, out var m) && m.IsSchemaBound))
                .ToList();

            var procedures = objects.Values.Where(o => o.Type == "P")
                .Select(o => new DbProcedure(o.Id, o.Schema, o.Name, Parameters(o), Definition(o)))
                .ToList();

            var functions = objects.Values.Where(o => o.Type is "FN" or "IF" or "TF" or "FS" or "FT")
                .Select(o =>
                {
                    var kind = o.Type switch
                    {
                        "FN" => DbFunctionKind.Scalar,
                        "IF" => DbFunctionKind.InlineTableValued,
                        "TF" => DbFunctionKind.MultiStatementTableValued,
                        "FS" => DbFunctionKind.ClrScalar,
                        _ => DbFunctionKind.ClrTableValued,
                    };
                    var returnValue = (parameters.GetValueOrDefault(o.ObjectId) ?? []).Where(p => p.Ordinal == 0).Select(p => p.DataType).FirstOrDefault();
                    var returnType = kind is DbFunctionKind.Scalar or DbFunctionKind.ClrScalar ? returnValue ?? "?" : "TABLE";
                    var definition = kind is DbFunctionKind.ClrScalar or DbFunctionKind.ClrTableValued ? null : Definition(o);
                    return new DbFunction(o.Id, o.Schema, o.Name, kind, Parameters(o), returnType,
                        columns.GetValueOrDefault(o.ObjectId) ?? [], definition);
                })
                .ToList();

            var dependencies = await ReadDependenciesAsync(ct);

            return new DatabaseInventory(
                database,
                schemas.Order(StringComparer.Ordinal).ToList(),
                tables.OrderBy(t => t.Id, StringComparer.Ordinal).ToList(),
                foreignKeys.OrderBy(f => f.Id, StringComparer.Ordinal).ToList(),
                views.OrderBy(v => v.Id, StringComparer.Ordinal).ToList(),
                procedures.OrderBy(p => p.Id, StringComparer.Ordinal).ToList(),
                functions.OrderBy(f => f.Id, StringComparer.Ordinal).ToList(),
                dependencies,
                diagnostics.OrderBy(d => d.Code, StringComparer.Ordinal).ThenBy(d => d.Message, StringComparer.Ordinal).ToList());
        }

        private async Task<List<DbTable>> ReadTablesAsync(Dictionary<int, ObjectRow> objects, Dictionary<int, List<DbColumn>> columns, CancellationToken ct)
        {
            var keyRows = await QueryAsync(KeyConstraintsSql, r => (
                ParentId: r.GetInt32("parent_object_id"),
                Name: r.GetString("name"),
                Type: r.GetString("type"),
                IsSystemNamed: r.GetBoolean("is_system_named"),
                IsClustered: r.GetString("index_type") == "CLUSTERED",
                KeyOrdinal: r.GetByte("key_ordinal"),
                Column: r.GetString("column_name")), "key constraints", ct);

            var keysByTable = keyRows
                .GroupBy(k => (k.ParentId, k.Name))
                .Select(g =>
                {
                    var first = g.First();
                    var table = objects[first.ParentId];
                    var keyColumns = g.OrderBy(k => k.KeyOrdinal).Select(k => k.Column).ToList();
                    var id = first.IsSystemNamed
                        ? $"{table.Id}:{first.Type}({string.Join(",", keyColumns.Select(DbIds.Part))})"
                        : DbIds.Object(table.Schema, first.Name);
                    if (first.IsSystemNamed)
                        SystemNamed("Key constraint", first.Name, id);
                    return (first.ParentId, first.Type, Key: new DbKeyConstraint(id, first.Name, first.IsSystemNamed, first.IsClustered, keyColumns));
                })
                .ToLookup(k => k.ParentId);

            return objects.Values.Where(o => o.Type == "U")
                .Select(o => new DbTable(
                    o.Id, o.Schema, o.Name,
                    columns.GetValueOrDefault(o.ObjectId) ?? [],
                    keysByTable[o.ObjectId].Where(k => k.Type == "PK").Select(k => k.Key).SingleOrDefault(),
                    keysByTable[o.ObjectId].Where(k => k.Type == "UQ").Select(k => k.Key).OrderBy(k => k.Id, StringComparer.Ordinal).ToList()))
                .ToList();
        }

        private async Task<List<DbForeignKey>> ReadForeignKeysAsync(Dictionary<int, ObjectRow> objects, CancellationToken ct)
        {
            var keyColumns = (await QueryAsync(ForeignKeyColumnsSql, r => (
                    ConstraintId: r.GetInt32("constraint_object_id"),
                    Ordinal: r.GetInt32("constraint_column_id"),
                    From: r.GetString("from_column"),
                    To: r.GetString("to_column")), "foreign key columns", ct))
                .ToLookup(c => c.ConstraintId);

            var rows = await QueryAsync(ForeignKeysSql, r => (
                ObjectId: r.GetInt32("object_id"),
                Schema: r.GetString("schema_name"),
                Name: r.GetString("name"),
                IsSystemNamed: r.GetBoolean("is_system_named"),
                FromId: r.GetInt32("parent_object_id"),
                ToId: r.GetInt32("referenced_object_id"),
                OnDelete: r.GetString("delete_referential_action_desc"),
                OnUpdate: r.GetString("update_referential_action_desc"),
                IsDisabled: r.GetBoolean("is_disabled"),
                IsNotTrusted: r.GetBoolean("is_not_trusted")), "foreign keys", ct);

            var result = new List<DbForeignKey>();
            foreach (var fk in rows)
            {
                if (!objects.TryGetValue(fk.FromId, out var from) || !objects.TryGetValue(fk.ToId, out var to))
                    continue; // involves a system table; not part of the user schema
                var pairs = keyColumns[fk.ObjectId].OrderBy(c => c.Ordinal).Select(c => new DbForeignKeyColumn(c.From, c.To)).ToList();
                var id = fk.IsSystemNamed
                    ? $"{from.Id}({string.Join(",", pairs.Select(p => DbIds.Part(p.FromColumn)))})->{to.Id}({string.Join(",", pairs.Select(p => DbIds.Part(p.ToColumn)))})"
                    : DbIds.Object(fk.Schema, fk.Name);
                if (fk.IsSystemNamed)
                    SystemNamed("Foreign key", fk.Name, id);
                result.Add(new DbForeignKey(id, fk.Name, fk.IsSystemNamed, from.Id, to.Id, pairs, fk.OnDelete, fk.OnUpdate, fk.IsDisabled, fk.IsNotTrusted));
            }
            return result;
        }

        private async Task<List<DbDependency>> ReadDependenciesAsync(CancellationToken ct)
        {
            var rows = await QueryAsync(DependenciesSql, r =>
            {
                string? Get(string column) => r.IsDBNull(column) ? null : r.GetString(column);
                var server = Get("referenced_server_name");
                var database = Get("referenced_database_name");
                var schema = Get("referenced_schema_name");
                var entity = Get("referenced_entity_name") ?? "";
                var resolvedSchema = Get("resolved_schema");
                var resolvedName = Get("resolved_name");
                var asWritten = string.Join('.', new[] { server, database, schema, entity }.Where(p => p is not null).Select(p => DbIds.Part(p!)));
                return new DbDependency(
                    DbIds.Object(r.GetString("referencing_schema"), r.GetString("referencing_name")),
                    resolvedSchema is not null && resolvedName is not null ? DbIds.Object(resolvedSchema, resolvedName) : null,
                    asWritten,
                    r.GetString("referenced_class_desc"),
                    r.GetBoolean("is_caller_dependent"),
                    r.GetBoolean("is_ambiguous"),
                    server is not null || database is not null);
            }, "dependencies", ct);

            var distinct = rows.Distinct().ToList();
            foreach (var d in distinct.Where(d => d.ReferencedId is null && !d.IsCrossDatabase && d.ReferencedClass == "OBJECT_OR_COLUMN"))
            {
                diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Info, DiagnosticCodes.UnresolvedDependency, DiagnosticSource.Database,
                    $"'{d.ReferencingId}' references '{d.ReferencedName}', which SQL Server could not resolve in this database " +
                    "(object missing, deferred name resolution, or caller-dependent schema)."));
            }

            return distinct
                .OrderBy(d => d.ReferencingId, StringComparer.Ordinal)
                .ThenBy(d => d.ReferencedName, StringComparer.Ordinal)
                .ThenBy(d => d.ReferencedClass, StringComparer.Ordinal)
                .ToList();
        }

        private void SystemNamed(string what, string name, string id)
            => diagnostics.Add(new AnalysisDiagnostic(DiagnosticSeverity.Info, DiagnosticCodes.SystemNamedConstraint, DiagnosticSource.Database,
                $"{what} '{name}' has a system-generated name that changes on every deploy; its ID is structural: '{id}'."));

        private async Task<List<T>> QueryAsync<T>(string sql, Func<SqlDataReader, T> map, string what, CancellationToken ct)
        {
            var result = new List<T>();
            try
            {
                await using var command = new SqlCommand(sql, connection, transaction) { CommandType = CommandType.Text };
                await using var reader = await command.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                    result.Add(map(reader));
            }
            catch (SqlException ex)
            {
                diagnostics.Add(Error(DiagnosticCodes.DatabaseQueryFailed, $"Reading {what} failed: {ex.Message}"));
            }
            return result;
        }
    }

    // ------------------------------------------------------------------ row helpers

    private sealed record ColumnRow(
        string Name, string DataType, bool IsNullable, DbIdentity? Identity, string? Computed, bool IsPersisted,
        string? DefaultDefinition, string? DefaultName)
    {
        public DbColumn ToColumn(string objectId, int ordinal)
            => new(DbIds.Column(objectId, Name), Name, ordinal, DataType, IsNullable, Identity, Computed, IsPersisted, DefaultDefinition, DefaultName);
    }

    private static ColumnRow ToColumnRow(this SqlDataReader r)
    {
        string? Get(string column) => r.IsDBNull(column) ? null : r.GetString(column);
        return new ColumnRow(
            r.GetString("name"),
            SqlTypeFormatter.Format(r.GetString("type_name"), r.GetString("type_schema"), r.GetBoolean("is_user_defined"),
                r.GetInt16("max_length"), r.GetByte("precision"), r.GetByte("scale")),
            r.GetBoolean("is_nullable"),
            r.IsDBNull("seed_value") ? null : new DbIdentity(r.GetInt64("seed_value"), r.GetInt64("increment_value")),
            Get("computed_definition"),
            r.GetBoolean("is_persisted"),
            Get("default_definition"),
            Get("default_name"));
    }

    private static bool IsDBNull(this SqlDataReader r, string column) => r.IsDBNull(r.GetOrdinal(column));
    private static string GetString(this SqlDataReader r, string column) => r.GetString(r.GetOrdinal(column));
    private static int GetInt32(this SqlDataReader r, string column) => r.GetInt32(r.GetOrdinal(column));
    private static long GetInt64(this SqlDataReader r, string column) => r.GetInt64(r.GetOrdinal(column));
    private static short GetInt16(this SqlDataReader r, string column) => r.GetInt16(r.GetOrdinal(column));
    private static byte GetByte(this SqlDataReader r, string column) => r.GetByte(r.GetOrdinal(column));
    private static bool GetBoolean(this SqlDataReader r, string column) => r.GetBoolean(r.GetOrdinal(column));
}
