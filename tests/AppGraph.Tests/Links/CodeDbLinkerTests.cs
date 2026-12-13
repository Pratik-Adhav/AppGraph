using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using AppGraph.Core.Links;
using AppGraph.Tests.CodeAnalysis;

namespace AppGraph.Tests.Links;

/// <summary>Stage 3c on in-memory projects compiled against real Dapper / SqlClient / EF Core, over an in-memory catalog.</summary>
public class CodeDbLinkerTests
{
    private const string P = "A/A.csproj|";

    // dbo.Products(ProductId, Name, Price), dbo.Orders(OrderId, CustomerId, Status), sales.Invoices(InvoiceId, OrderId, Total, note_text)
    // procedures dbo.usp_Archive, sales.usp_Close
    private static DatabaseInventory Catalog()
    {
        static DbTable Table(string schema, string name, params string[] columns)
        {
            var id = $"{schema}.{name}";
            return new DbTable(id, schema, name,
                columns.Select((c, i) => new DbColumn($"{id}.{c}", c, i + 1, "int", false, null, null, false, null, null)).ToList(), null, []);
        }

        return new DatabaseInventory("Shop", ["dbo", "sales"],
            [Table("dbo", "Orders", "OrderId", "CustomerId", "Status"), Table("dbo", "Products", "ProductId", "Name", "Price"),
             Table("sales", "Invoices", "InvoiceId", "OrderId", "Total", "note_text")],
            [], [],
            [new DbProcedure("dbo.usp_Archive", "dbo", "usp_Archive", [], "CREATE PROCEDURE dbo.usp_Archive AS SELECT 1"),
             new DbProcedure("sales.usp_Close", "sales", "usp_Close", [], "CREATE PROCEDURE sales.usp_Close AS SELECT 1")],
            [], [], []);
    }

    private static async Task<CodeDbLinkInventory> Link(string code)
    {
        using var sln = new AdhocSolution();
        sln.AddProject("A", new Dictionary<string, string> { ["Code.cs"] = code },
            extraReferences: AdhocSolution.DataAccessReferences.AddRange(AdhocSolution.AspNetCoreReferences));
        return await sln.LinkAsync(Catalog());
    }

    private static List<string> Edges(CodeDbLinkInventory l)
        => l.Executes.Select(e => $"{Short(e.MemberId)} EXECUTES {e.ProcedureId} {e.Technology} {e.Via}")
            .Concat(l.TableAccesses.Select(a =>
                $"{Short(a.MemberId)} {a.Access}{(a.Operation is { } op ? " " + op : "")} {a.ObjectId} [{string.Join(",", a.Columns.Select(c => c[(c.LastIndexOf('.') + 1)..]))}] {a.Technology} {a.Via}"))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static List<string> Codes(CodeDbLinkInventory l) => l.Diagnostics.Select(d => $"{d.Code} {d.Location?.StartLine}").ToList();

    private static string Short(string memberId)
    {
        var withoutParameters = memberId.Split('(')[0];
        return withoutParameters[(withoutParameters.LastIndexOf('.') + 1)..];
    }

    [Fact]
    public async Task Dapper_constants_procedures_and_runtime_sql()
    {
        var links = await Link("""
            using System.Data;
            using Dapper;
            public class Repo
            {
                private const string Table = "dbo.Products";
                private const string Select = "SELECT Name FROM " + Table + " WHERE ProductId = @id";
                public void Folded(IDbConnection c) => c.Query<int>(Select, new { id = 1 });
                public void Interpolated(IDbConnection c) => c.Execute($"DELETE FROM {Table} WHERE Price = 0");
                public void Proc(IDbConnection c) => c.Execute("usp_Archive", commandType: CommandType.StoredProcedure);
                public void MissingProc(IDbConnection c) => c.Execute("dbo.nope", commandType: CommandType.StoredProcedure);
                public void Runtime(IDbConnection c, string where) => c.Query<int>("SELECT 1 FROM dbo.Orders WHERE " + where);
                public void TypeVariable(IDbConnection c, CommandType t) => c.Execute("sales.usp_Close", commandType: t);
                public void Definition(IDbConnection c) => c.Execute(new CommandDefinition("EXEC sales.usp_Close"));
                public void Dynamic(IDbConnection c) => c.Execute("DECLARE @s NVARCHAR(100) = N'x'; EXEC (@s); SELECT Status FROM dbo.Orders");
            }
            """);

        Assert.Equal(
            [
                "Definition EXECUTES sales.usp_Close Dapper InlineSql",
                "Dynamic Read dbo.Orders [Status] Dapper InlineSql",
                "Folded Read dbo.Products [Name,ProductId] Dapper InlineSql",
                "Interpolated Read dbo.Products [Price] Dapper InlineSql",
                "Interpolated Write Delete dbo.Products [] Dapper InlineSql",
                "Proc EXECUTES dbo.usp_Archive Dapper StoredProcedureCommand",
            ],
            Edges(links));
        Assert.Equal(
            ["LINK005 9", "LINK003 10", "LINK001 11", "LINK001 12", "LINK006 14"],
            links.Diagnostics.Select(d => $"{(d.Code == DiagnosticCodes.SqlSchemaAssumed ? "LINK005" : d.Code)} {d.Location!.StartLine}"));
        Assert.Equal(DiagnosticSeverity.Info, links.Diagnostics[0].Severity); // 'usp_Archive' without schema: resolved in dbo
    }

    [Fact]
    public async Task AdoNet_commands_traced_within_the_member()
    {
        var links = await Link("""
            using System.Data;
            using System.Data.Common;
            using Microsoft.Data.SqlClient;
            public class Ado
            {
                private SqlCommand _field = new();
                public void Ctor(SqlConnection c) { using var cmd = new SqlCommand("sales.usp_Close", c); cmd.CommandType = CommandType.StoredProcedure; cmd.ExecuteNonQuery(); }
                public void Interface(IDbConnection c) { using var cmd = c.CreateCommand(); cmd.CommandText = "UPDATE dbo.Orders SET Status = 1 WHERE OrderId = 2"; cmd.ExecuteNonQuery(); }
                public void Reader(DbConnection c) { var cmd = c.CreateCommand(); cmd.CommandText = "SELECT Total FROM sales.Invoices"; using var r = cmd.ExecuteReader(); }
                public void Field() => _field.ExecuteNonQuery();
                public void Ambiguous(SqlConnection c, bool b) { var cmd = new SqlCommand("SELECT 1 FROM dbo.Orders", c); if (b) cmd.CommandText = "SELECT 2 FROM dbo.Products"; cmd.ExecuteScalar(); }
                public void NoText(SqlConnection c) { var cmd = c.CreateCommand(); cmd.ExecuteNonQuery(); }
            }
            """);

        Assert.Equal(
            [
                "Ctor EXECUTES sales.usp_Close AdoNet StoredProcedureCommand",
                "Interface Read dbo.Orders [OrderId] AdoNet InlineSql",
                "Interface Write Update dbo.Orders [Status] AdoNet InlineSql",
                "Reader Read sales.Invoices [Total] AdoNet InlineSql",
            ],
            Edges(links));
        Assert.Equal(["LINK002 10", "LINK004 11", "LINK004 12"], Codes(links));
    }

    [Fact]
    public async Task Ef_core_mapping_rules_and_precedence()
    {
        var links = await Link("""
            using System.ComponentModel.DataAnnotations.Schema;
            using Microsoft.EntityFrameworkCore;
            using Microsoft.EntityFrameworkCore.Metadata.Builders;
            public class Invoice { public int InvoiceId { get; set; } public string Notes { get; set; } = ""; }
            [Table("Products", Schema = "dbo")] public class Item { public int ProductId { get; set; } }
            public class Order { public int OrderId { get; set; } }
            public class Ghost { public int Id { get; set; } }
            public class ShopContext : DbContext
            {
                public DbSet<Invoice> Invoices { get; set; } = null!;   // DbSet name + HasDefaultSchema("sales")
                public DbSet<Item> Things { get; set; } = null!;        // [Table] wins over "Things"
                public DbSet<Order> OrderSet { get; set; } = null!;     // fluent ToTable in a configuration class
                public DbSet<Ghost> Ghosts { get; set; } = null!;       // sales.Ghosts does not exist
                protected override void OnModelCreating(ModelBuilder b)
                {
                    b.HasDefaultSchema("sales");
                    b.ApplyConfiguration(new OrderConfiguration());
                    b.Entity<Invoice>().Property(i => i.Notes).HasColumnName("note_text");
                }
            }
            public class OrderConfiguration : IEntityTypeConfiguration<Order>
            {
                public void Configure(EntityTypeBuilder<Order> builder) => builder.ToTable("Orders", "dbo");
            }
            """);

        Assert.Equal(
            ["Ghost -> - sales.Ghosts DbSetPropertyName", "Invoice -> sales.Invoices sales.Invoices DbSetPropertyName",
             "Item -> dbo.Products dbo.Products TableAttribute", "Order -> dbo.Orders dbo.Orders FluentToTable"],
            links.EfMappings.Select(m => $"{m.EntityTypeId[P.Length..]} -> {m.TableId ?? "-"} {m.MappedName} {m.Rule}"));
        Assert.Equal(DiagnosticCodes.EntityTableUnresolved, Assert.Single(links.Diagnostics).Code);
    }

    [Fact]
    public async Task Ef_core_usage_classification()
    {
        var links = await Link("""
            using System.Collections.Generic;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            public class Invoice { public int InvoiceId { get; set; } public int OrderId { get; set; } public decimal Total { get; set; } public string Notes { get; set; } = ""; }
            public class Order { public int OrderId { get; set; } public int Status { get; set; } public List<Invoice> Invoices { get; set; } = new(); }
            public class ShopContext : DbContext
            {
                public DbSet<Invoice> Invoices { get; set; } = null!;
                public DbSet<Order> Orders { get; set; } = null!;
                protected override void OnModelCreating(ModelBuilder b)
                {
                    b.Entity<Invoice>().ToTable("Invoices", "sales");
                    b.Entity<Invoice>().Property(i => i.Notes).HasColumnName("note_text");
                }
            }
            public class Usage
            {
                private readonly ShopContext _db = null!;
                public List<Order> Query() => _db.Orders.Include(o => o.Invoices).Where(o => o.Status == 1).ToList();
                public Order? ViaSet() => _db.Set<Order>().FirstOrDefault();
                public void Insert(Order o) => _db.Add(o);
                public void Delete(Invoice i) => _db.Invoices.Remove(i);
                public void Update(Invoice i) => _db.Invoices.Update(i);
                public void AttachOnly(Invoice i) => _db.Invoices.Attach(i);
                public int Bulk() => _db.Invoices.Where(i => i.Total == 0).ExecuteUpdate(s => s.SetProperty(i => i.Notes, "zero").SetProperty(i => i.Total, 1m));
                public int Purge() => _db.Orders.Where(o => o.Status == 9).ExecuteDelete();
                public int Raw() => _db.Database.ExecuteSqlRaw("EXEC dbo.usp_Archive");
                public List<Invoice> FromSql(int id) => _db.Invoices.FromSql($"SELECT * FROM sales.Invoices WHERE OrderId = {id}").ToList();
                public Task<int> Interpolated(int status) => _db.Database.ExecuteSqlAsync($"UPDATE dbo.Orders SET Status = {status}");
                public List<Order> Unsafe(string sql) => _db.Orders.FromSqlRaw(sql).ToList();
            }
            """);

        Assert.Equal(
            [
                "Bulk Write Update sales.Invoices [Total,note_text] EfCore EfEntity", // ordinal: uppercase first
                "Delete Write Delete sales.Invoices [] EfCore EfEntity",
                "FromSql Read sales.Invoices [InvoiceId,OrderId,Total,note_text] EfCore InlineSql", // SELECT * expanded; no EfEntity read
                "Insert Write Insert dbo.Orders [] EfCore EfEntity",
                "Interpolated Write Update dbo.Orders [Status] EfCore InlineSql",
                "Purge Write Delete dbo.Orders [] EfCore EfEntity",
                "Query Read dbo.Orders [] EfCore EfEntity",
                "Query Read sales.Invoices [] EfCore EfEntity",     // Include navigation
                "Raw EXECUTES dbo.usp_Archive EfCore InlineSql",
                "Update Write Update sales.Invoices [] EfCore EfEntity",
                "ViaSet Read dbo.Orders [] EfCore EfEntity",
            ],
            Edges(links));
        Assert.Equal(["LINK001 31"], Codes(links)); // FromSqlRaw(sql) with a parameter; AttachOnly runs no SQL
    }

    [Fact]
    public async Task Ef_core_navigations_in_projections_and_queries_built_in_locals()
    {
        // Found on a real application: navigations used inside Select/Where/Any (not Include) and queries continued through a
        // local variable were not seen, so the joined tables were missing.
        var links = await Link("""
            using System.Collections.Generic;
            using System.ComponentModel.DataAnnotations.Schema;
            using System.Linq;
            using System.Threading.Tasks;
            using Microsoft.EntityFrameworkCore;
            public class Invoice { public int InvoiceId { get; set; } public int OrderId { get; set; } public decimal Total { get; set; } }
            [Table("Products", Schema = "dbo")] public class Item { public int ProductId { get; set; } }
            public class Order { public int OrderId { get; set; } public int Status { get; set; } public Item Item { get; set; } = null!; public List<Invoice> Invoices { get; set; } = new(); }
            public class OrderDto { public int Id { get; set; } public SummaryDto Summary { get; set; } = null!; }
            public class SummaryDto { public decimal Total { get; set; } }
            public class ShopContext : DbContext
            {
                public DbSet<Order> Orders { get; set; } = null!;
                public DbSet<Item> Items { get; set; } = null!;
                protected override void OnModelCreating(ModelBuilder b) => b.Entity<Invoice>().ToTable("Invoices", "sales");
            }
            public class Usage
            {
                private readonly ShopContext _db = null!;

                // Built in a local, filtered later, projected at the end: Item (Where) and Invoices (Select) are joined.
                public Task<List<OrderDto>> Summaries(int? status)
                {
                    var query = _db.Orders.AsQueryable();
                    if (status.HasValue)
                        query = query.Where(o => o.Status == status.Value && o.Item.ProductId > 0);
                    return query.Select(o => new OrderDto { Id = o.OrderId, Summary = new SummaryDto { Total = o.Invoices.Sum(i => i.Total) } }).ToListAsync();
                }

                // Only the order's own columns: no other table.
                public List<int> Ids() => _db.Orders.Select(o => o.OrderId).ToList();
            }
            """);

        Assert.Equal(
            [
                "Ids Read dbo.Orders [] EfCore EfEntity",
                "Summaries Read dbo.Orders [] EfCore EfEntity",
                "Summaries Read dbo.Products [] EfCore EfEntity",  // o.Item in Where, through the local
                "Summaries Read sales.Invoices [] EfCore EfEntity", // o.Invoices in Select (DTO properties are not entities)
            ],
            Edges(links));
    }
}
