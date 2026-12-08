using AppGraph.Core.Diagnostics;
using AppGraph.Core.Links;

namespace AppGraph.Tests.Links;

/// <summary>Stage 3c: SampleShop C# ↔ SampleShopDb links must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(LinkCollection.Name)]
public class SampleShopLinkTests(LinkFixture fixture)
{
    private const string Data = "src/SampleShop.Data/SampleShop.Data.csproj|";

    private CodeDbLinkInventory L
    {
        get
        {
            Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
            return fixture.Links;
        }
    }

    [SkippableFact]
    public void Ef_core_entity_mappings() => Assert.Equal(
        [
            "SampleShop.Data.Ef.Category -> dbo.Categories DbSetPropertyName",
            "SampleShop.Data.Ef.Customer -> dbo.Customers TableAttribute",
            "SampleShop.Data.Ef.OrderAuditEntry -> audit.OrderAudit FluentToTable",
        ],
        L.EfMappings.Select(m => $"{m.EntityTypeId.Replace(Data, "")} -> {m.TableId} {m.Rule}"));

    [SkippableFact]
    public void Executes_stored_procedures() => Assert.Equal(
        [
            "M:SampleShop.Data.Ado.OrderAdminCommands.CancelAsync(System.Int32) -> dbo.usp_CancelOrder AdoNet StoredProcedureCommand @OrderAdminCommands.cs:20",
            "M:SampleShop.Data.Ef.CatalogRepository.DeleteCustomerAsync(System.Int32) -> dbo.usp_DeleteCustomer EfCore InlineSql @CatalogRepository.cs:31",
            "M:SampleShop.Data.OrderRepository.CreateAsync(System.Int32,System.Int32,System.Int32,System.Decimal) -> dbo.usp_CreateOrder Dapper StoredProcedureCommand @OrderRepository.cs:24",
            "M:SampleShop.Data.ProductRepository.SearchAsync(System.String,System.Boolean) -> dbo.usp_SearchProducts Dapper StoredProcedureCommand @ProductRepository.cs:42",
        ],
        L.Executes.Select(e => $"{e.MemberId.Replace(Data, "")} -> {e.ProcedureId} {e.Technology} {e.Via} @{Sites(e.Locations)}"));

    [SkippableFact]
    public void Reads_and_writes_tables() => Assert.Equal(
        [
            "M:SampleShop.Data.Ado.OrderAdminCommands.CountOrdersAsync(System.Int32) Read dbo.Orders [CustomerId] AdoNet InlineSql @OrderAdminCommands.cs:30",
            "M:SampleShop.Data.Ef.CatalogRepository.AddCategoryAsync(System.String) Write Insert dbo.Categories [] EfCore EfEntity @CatalogRepository.cs:16",
            "M:SampleShop.Data.Ef.CatalogRepository.GetAuditTrailAsync(System.Int32) Read audit.OrderAudit [Action, AuditId, ChangedAtUtc, OrderId] EfCore InlineSql @CatalogRepository.cs:26",
            "M:SampleShop.Data.Ef.CatalogRepository.GetCategoriesAsync Read dbo.Categories [] EfCore EfEntity @CatalogRepository.cs:12",
            "M:SampleShop.Data.Ef.CatalogRepository.RenameCustomerAsync(System.Int32,System.String) Write Update dbo.Customers [FullName] EfCore EfEntity @CatalogRepository.cs:21",
            "M:SampleShop.Data.OrderRepository.GetByIdAsync(System.Int32) Read dbo.Orders [CreatedAtUtc, CustomerId, OrderId, Status, Total] Dapper InlineSql @OrderRepository.cs:16",
            "M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) Read dbo.Products [ProductId, StockQuantity] Dapper InlineSql @ProductRepository.cs:36",
            "M:SampleShop.Data.ProductRepository.AdjustStockAsync(System.Int32,System.Int32) Write Update dbo.Products [StockQuantity] Dapper InlineSql @ProductRepository.cs:36",
            "M:SampleShop.Data.ProductRepository.GetAllAsync Read dbo.Products [Name, ProductId, StockQuantity, UnitPrice] Dapper InlineSql @ProductRepository.cs:20",
            "M:SampleShop.Data.ProductRepository.GetByIdAsync(System.Int32) Read dbo.Products [Name, ProductId, StockQuantity, UnitPrice] Dapper InlineSql @ProductRepository.cs:28",
        ],
        L.TableAccesses.Select(a =>
            $"{a.MemberId.Replace(Data, "")} {a.Access}{(a.Operation is { } op ? " " + op : "")} {a.ObjectId} " +
            $"[{string.Join(", ", a.Columns.Select(c => c[(c.LastIndexOf('.') + 1)..]))}] {a.Technology} {a.Via} @{Sites(a.Locations)}"));

    [SkippableFact]
    public void Runtime_built_sql_is_a_diagnostic_and_never_an_edge()
    {
        var l = L;
        Assert.Equal(
            [
                (DiagnosticCodes.SqlNotConstant, "src/SampleShop.Data/Ado/OrderAdminCommands.cs", 39),
                (DiagnosticCodes.SqlNotConstant, "src/SampleShop.Data/Ef/CatalogRepository.cs", 35),
            ],
            l.Diagnostics.Select(d => (d.Code, d.Location!.Path, d.Location.StartLine)));
        Assert.DoesNotContain(l.TableAccesses, a => a.MemberId.Contains("PurgeAsync") || a.MemberId.Contains("SearchCustomersAsync"));
        Assert.DoesNotContain(l.Executes, e => e.MemberId.Contains("PurgeAsync") || e.MemberId.Contains("SearchCustomersAsync"));
    }

    [SkippableFact]
    public void Ef_from_sql_reads_only_what_its_sql_reads()
    {
        // AuditEntries.FromSql(...) replaces the mapped table with the SQL: one InlineSql read, no EfEntity read.
        var reads = L.TableAccesses.Where(a => a.MemberId.Contains("GetAuditTrailAsync")).ToList();
        Assert.Equal(("audit.OrderAudit", LinkVia.InlineSql), (Assert.Single(reads).ObjectId, reads[0].Via));
    }

    [SkippableFact]
    public void Two_runs_produce_identical_links()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(fixture.Links), System.Text.Json.JsonSerializer.Serialize(fixture.SecondRun));
    }

    private static string Sites(IEnumerable<AppGraph.Core.Code.SourceLocation> locations)
        => string.Join(",", locations.Select(l => $"{Path.GetFileName(l.Path)}:{l.StartLine}"));
}
