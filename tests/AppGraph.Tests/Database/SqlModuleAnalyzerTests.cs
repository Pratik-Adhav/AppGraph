using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using AppGraph.DbAnalysis;

namespace AppGraph.Tests.Database;

/// <summary>Stage 3b on hand-written modules over a small in-memory catalog (no database needed).</summary>
public class SqlModuleAnalyzerTests
{
    // dbo.T(Id identity, A, B, Calc computed, Ver rowversion), dbo.U(Id, TId, C), sales.S(Id, X), dbo.Log(Id identity, Msg),
    // dbo.V view(Id, A), dbo.p_target proc, dbo.fn_scalar / dbo.fn_table functions.
    private static DatabaseInventory Catalog(params (string Id, SqlModuleKind Kind, string Definition)[] modules)
    {
        static DbColumn Col(string table, string name, int ordinal, bool identity = false, string? computed = null, string type = "int")
            => new($"{table}.{name}", name, ordinal, type, false, identity ? new DbIdentity(1, 1) : null, computed, false, null, null);

        var tables = new[]
        {
            new DbTable("dbo.T", "dbo", "T",
                [Col("dbo.T", "Id", 1, identity: true), Col("dbo.T", "A", 2), Col("dbo.T", "B", 3), Col("dbo.T", "Calc", 4, computed: "([A]+[B])"), Col("dbo.T", "Ver", 5, type: "rowversion")],
                null, []),
            new DbTable("dbo.U", "dbo", "U", [Col("dbo.U", "Id", 1), Col("dbo.U", "TId", 2), Col("dbo.U", "C", 3)], null, []),
            new DbTable("sales.S", "sales", "S", [Col("sales.S", "Id", 1), Col("sales.S", "X", 2)], null, []),
            new DbTable("dbo.Log", "dbo", "Log", [Col("dbo.Log", "Id", 1, identity: true), Col("dbo.Log", "Msg", 2)], null, []),
        };
        var views = new List<DbView> { new("dbo.V", "dbo", "V", [Col("dbo.V", "Id", 1), Col("dbo.V", "A", 2)], "CREATE VIEW dbo.V AS SELECT Id, A FROM dbo.T", false) };
        var procedures = new List<DbProcedure> { new("dbo.p_target", "dbo", "p_target", [], "CREATE PROCEDURE dbo.p_target AS SELECT 1") };
        var functions = new List<DbFunction>
        {
            new("dbo.fn_scalar", "dbo", "fn_scalar", DbFunctionKind.Scalar, [], "int", [], "CREATE FUNCTION dbo.fn_scalar() RETURNS INT AS BEGIN RETURN 1 END"),
            new("dbo.fn_table", "dbo", "fn_table", DbFunctionKind.InlineTableValued, [], "TABLE", [Col("dbo.fn_table", "Id", 1)], "CREATE FUNCTION dbo.fn_table() RETURNS TABLE AS RETURN SELECT 1 AS Id"),
        };

        foreach (var (id, kind, definition) in modules)
        {
            var schema = id[..id.IndexOf('.')];
            var name = id[(id.IndexOf('.') + 1)..];
            switch (kind)
            {
                case SqlModuleKind.Procedure: procedures.Add(new DbProcedure(id, schema, name, [], definition)); break;
                case SqlModuleKind.View: views.Add(new DbView(id, schema, name, [], definition, false)); break;
                default: functions.Add(new DbFunction(id, schema, name, DbFunctionKind.Scalar, [], "int", [], definition)); break;
            }
        }

        return new DatabaseInventory("TestDb", ["dbo", "sales"], tables, [], views, procedures, functions, [], []);
    }

    private static SqlRelationshipInventory Proc(string body)
        => SqlModuleAnalyzer.Analyze(Catalog(("dbo.p", SqlModuleKind.Procedure, "CREATE PROCEDURE dbo.p AS\nBEGIN\n" + body + "\nEND")));

    private static List<string> Reads(SqlRelationshipInventory r) => r.Reads.Where(e => e.ModuleId == "dbo.p").Select(e => e.ObjectId).ToList();

    private static List<string> Writes(SqlRelationshipInventory r)
        => r.Writes.Where(e => e.ModuleId == "dbo.p").Select(e => $"{e.ObjectId} {e.Operation} [{string.Join(",", e.Columns.Select(c => c[(c.LastIndexOf('.') + 1)..]))}]").ToList();

    private static List<string> ColumnReads(SqlRelationshipInventory r)
        => r.ColumnAccesses.Where(c => c.ModuleId == "dbo.p" && c.Access == ColumnAccessKind.Read).Select(c => c.ColumnId).ToList();

    private static List<string> Codes(SqlRelationshipInventory r) => r.Diagnostics.Where(d => d.Location?.Path == "dbo.p").Select(d => d.Code).ToList();

    [Fact]
    public void Ctes_shadow_tables_and_chain()
    {
        var r = Proc("""
            WITH T AS (SELECT u.Id, u.C FROM dbo.U AS u),
                 Second AS (SELECT Id FROM T)
            SELECT s.Id FROM Second AS s JOIN T ON T.Id = s.Id;
            SELECT A FROM T; -- new statement: the CTE is out of scope, this is the table again (schema assumed)
            """);

        Assert.Equal(["dbo.T", "dbo.U"], Reads(r));
        Assert.Equal(["dbo.T.A", "dbo.U.C", "dbo.U.Id"], ColumnReads(r));
        Assert.Equal([DiagnosticCodes.SqlSchemaAssumed], Codes(r));
        Assert.Equal(6, Assert.Single(r.Reads, e => e.ModuleId == "dbo.p" && e.ObjectId == "dbo.T").Lines.Single()); // CREATE(1) BEGIN(2) WITH(3) ... SELECT A FROM T(6)
    }

    [Fact]
    public void Update_with_alias_from_join_and_correlated_subquery()
    {
        var r = Proc("""
            UPDATE t SET t.A = u.C, B = B + 1
            FROM dbo.T AS t INNER JOIN dbo.U AS u ON u.TId = t.Id
            WHERE EXISTS (SELECT 1 FROM sales.S AS s WHERE s.Id = t.Id);
            """);

        Assert.Equal(["dbo.T Update [A,B]"], Writes(r));
        Assert.Equal(["dbo.T", "dbo.U", "sales.S"], Reads(r));
        Assert.Equal(["dbo.T.B", "dbo.T.Id", "dbo.U.C", "dbo.U.TId", "sales.S.Id"], ColumnReads(r));
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Insert_forms_select_into_output_into_and_truncate()
    {
        var r = Proc("""
            INSERT INTO dbo.T VALUES (1, 2);
            INSERT INTO dbo.U (Id, TId, C) SELECT Id, Id, A FROM dbo.T;
            DELETE FROM dbo.U OUTPUT deleted.Id INTO dbo.Log (Msg) WHERE C = 0;
            SELECT * INTO #copy FROM dbo.V;
            TRUNCATE TABLE sales.S;
            """);

        Assert.Equal(
            [
                "dbo.Log Insert [Msg]",       // OUTPUT INTO
                "dbo.T Insert [A,B]",         // no column list: insertable columns (not identity, computed, rowversion)
                "dbo.U Insert [C,Id,TId]",
                "dbo.U Delete []",            // same object: ordered by operation (Insert, Update, Delete, Merge)
                "sales.S Delete []",          // TRUNCATE
            ],
            Writes(r));
        Assert.Equal(["dbo.T", "dbo.U", "dbo.V"], Reads(r)); // #copy is a temp table: not an edge
        Assert.Contains("dbo.V.A", ColumnReads(r));            // SELECT * expanded
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Merge_target_alias_source_and_actions()
    {
        var r = Proc("""
            MERGE dbo.T AS tgt
            USING dbo.U AS src ON tgt.Id = src.TId
            WHEN MATCHED AND src.C > 0 THEN UPDATE SET A = src.C
            WHEN NOT MATCHED THEN INSERT (A, B) VALUES (src.C, 0)
            WHEN NOT MATCHED BY SOURCE THEN DELETE;
            """);

        Assert.Equal(["dbo.T Merge [A,B]"], Writes(r));
        Assert.Equal(["dbo.T", "dbo.U"], Reads(r));
        Assert.Equal(["dbo.T.Id", "dbo.U.C", "dbo.U.TId"], ColumnReads(r));
    }

    [Fact]
    public void Calls_procedures_functions_system_and_cross_database()
    {
        var r = Proc("""
            EXEC dbo.p_target;
            EXEC sp_who;
            EXEC OtherDb.dbo.remote_proc;
            EXEC dbo.missing_proc;
            SELECT dbo.fn_scalar(), f.Id FROM dbo.fn_table() AS f;
            INSERT INTO dbo.Log (Msg) EXEC dbo.p_target;
            """);

        Assert.Equal(
            ["OtherDb.dbo.remote_proc CrossDatabase -", "dbo.fn_scalar Function dbo.fn_scalar", "dbo.fn_table Function dbo.fn_table",
             "dbo.missing_proc Unresolved -", "dbo.p_target Procedure dbo.p_target", "sp_who SystemProcedure -"], // ordinal: 'O' < 'd'

            r.Calls.Where(c => c.ModuleId == "dbo.p").Select(c => $"{c.TargetName} {c.TargetKind} {c.TargetId ?? "-"}"));
        Assert.Equal([3, 8], Assert.Single(r.Calls, c => c.TargetName == "dbo.p_target").Lines);
        Assert.Equal(["dbo.Log Insert [Msg]"], Writes(r));
        Assert.Equal([DiagnosticCodes.SqlObjectUnresolved], Codes(r));
    }

    [Fact]
    public void Every_dynamic_sql_form_is_reported_and_not_parsed()
    {
        var r = Proc("""
            DECLARE @sql NVARCHAR(MAX) = N'DELETE FROM dbo.T', @proc SYSNAME = N'dbo.p_target';
            EXEC (@sql);
            EXEC (N'UPDATE dbo.U SET C = 1');
            EXEC sys.sp_executesql @sql;
            EXEC sp_executesql N'SELECT * FROM sales.S';
            EXEC @proc;
            """);

        var module = Assert.Single(r.Modules, m => m.ModuleId == "dbo.p");
        Assert.Equal(Analyzability.Partial, module.Analyzability);
        Assert.Equal([4, 5, 6, 7, 8], module.DynamicSqlLines);
        Assert.Empty(Reads(r));
        Assert.Empty(Writes(r)); // even the literal strings are never parsed
        Assert.Equal(5, Codes(r).Count(c => c == DiagnosticCodes.DynamicSql));
    }

    [Fact]
    public void Temp_tables_table_variables_and_derived_tables_are_not_edges()
    {
        var r = Proc("""
            DECLARE @ids TABLE (Id INT);
            CREATE TABLE #work (Id INT);
            INSERT INTO @ids (Id) SELECT Id FROM dbo.T;
            INSERT INTO #work SELECT Id FROM @ids;
            SELECT d.Total FROM (SELECT SUM(C) AS Total FROM dbo.U) AS d;
            UPDATE #work SET Id = 0;
            """);

        Assert.Equal(["dbo.T", "dbo.U"], Reads(r));
        Assert.Empty(Writes(r));
        Assert.Equal(["dbo.T.Id", "dbo.U.C"], ColumnReads(r));
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Ambiguous_and_unresolved_names_are_reported()
    {
        var r = Proc("""
            SELECT Id FROM dbo.T JOIN dbo.U ON U.TId = T.Id;
            SELECT Nope FROM dbo.T;
            SELECT z.A FROM dbo.T AS t;
            SELECT * FROM dbo.Missing;
            """);

        Assert.Equal(
            [DiagnosticCodes.SqlColumnAmbiguous, DiagnosticCodes.SqlColumnUnresolved, DiagnosticCodes.SqlColumnUnresolved, DiagnosticCodes.SqlObjectUnresolved],
            r.Diagnostics.Where(d => d.Location?.Path == "dbo.p").OrderBy(d => d.Location!.StartLine).Select(d => d.Code));
    }

    [Fact]
    public void Count_star_reads_no_columns_and_order_by_aliases_are_not_columns()
    {
        var r = Proc("SELECT COUNT(*) AS N, A AS Alias FROM dbo.T GROUP BY A ORDER BY Alias;");

        Assert.Equal(["dbo.T.A"], ColumnReads(r));
        Assert.Empty(Codes(r));
    }

    [Fact]
    public void Parse_errors_make_the_module_unanalyzable()
    {
        var r = SqlModuleAnalyzer.Analyze(Catalog(("dbo.broken", SqlModuleKind.Procedure, "CREATE PROCEDURE dbo.broken AS SELEC 1 FROM")));

        Assert.Equal(Analyzability.None, Assert.Single(r.Modules, m => m.ModuleId == "dbo.broken").Analyzability);
        Assert.Contains(r.Diagnostics, d => d.Code == DiagnosticCodes.SqlParseFailed && d.Location!.Path == "dbo.broken");
    }

    [Fact]
    public void Cross_check_reports_both_directions_of_disagreement()
    {
        var db = Catalog(("dbo.p", SqlModuleKind.Procedure, "CREATE PROCEDURE dbo.p AS SELECT A FROM dbo.T"));
        db = db with
        {
            Dependencies =
            [
                new DbDependency("dbo.p", "dbo.U", "dbo.U", "OBJECT_OR_COLUMN", false, false, false), // catalog only
                new DbDependency("dbo.V", "dbo.T", "dbo.T", "OBJECT_OR_COLUMN", false, false, false), // agrees
            ],
        };

        var r = SqlModuleAnalyzer.Analyze(db);

        Assert.Equal(
            ["dbo.V dbo.T Agree", "dbo.p dbo.T ParserOnly", "dbo.p dbo.U CatalogOnly"], // ordinal: 'V' < 'p'
            r.DependencyCheck.Select(c => $"{c.ModuleId} {c.ReferencedId} {c.Agreement}"));
        Assert.Equal(2, r.Diagnostics.Count(d => d.Code == DiagnosticCodes.DependencyDisagreement));
    }
}
