using AppGraph.Core.Database;
using AppGraph.Core.Diagnostics;
using AppGraph.DbAnalysis;

namespace AppGraph.Tests.Database;

/// <summary>Stage 3b: SampleShopDb module relationships must match fixtures/SampleShop/EXPECTED.md exactly.</summary>
[Collection(DatabaseCollection.Name)]
public class SampleShopDbRelationshipTests(DatabaseFixture fixture)
{
    private SqlRelationshipInventory R
    {
        get
        {
            Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
            return SqlModuleAnalyzer.Analyze(fixture.Inventory);
        }
    }

    [SkippableFact]
    public void Modules_and_analyzability() => Assert.Equal(
        [
            "audit.usp_LogOrderAction Procedure Full",
            "dbo.fn_OrderTotal Function Full",
            "dbo.fn_ProductsInCategory Function Full",
            "dbo.usp_CancelOrder Procedure Full",
            "dbo.usp_CreateOrder Procedure Full",
            "dbo.usp_DeleteCustomer Procedure Full",
            "dbo.usp_GetCustomerOrderStats Procedure Full",
            "dbo.usp_GetProductById Procedure Full",
            "dbo.usp_SearchProducts Procedure Partial",
            "dbo.usp_UpdateProductPrice Procedure Full",
            "dbo.usp_UpsertProduct Procedure Full",
            "dbo.vw_OrderSummary View Full",
            "dbo.vw_ProductCatalog View Full",
        ],
        R.Modules.Select(m => $"{m.ModuleId} {m.Kind} {m.Analyzability}"));

    /// <summary>Lines are 1-based within each module definition.</summary>
    [SkippableFact]
    public void Reads() => Assert.Equal(
        [
            "dbo.fn_OrderTotal -> dbo.OrderLines @6",
            "dbo.fn_ProductsInCategory -> dbo.Products @6,7,8",
            "dbo.usp_CancelOrder -> dbo.OrderLines @8",
            "dbo.usp_CancelOrder -> dbo.Orders @7",
            "dbo.usp_CreateOrder -> dbo.Products @11,19",
            "dbo.usp_DeleteCustomer -> dbo.Customers @8",
            "dbo.usp_DeleteCustomer -> dbo.Orders @9",
            "dbo.usp_GetCustomerOrderStats -> dbo.Customers @20,22,27",
            "dbo.usp_GetCustomerOrderStats -> dbo.OrderLines @25,26",
            "dbo.usp_GetCustomerOrderStats -> dbo.Orders @11,12,13,26,27",
            "dbo.usp_GetProductById -> dbo.Products @7",
            "dbo.usp_UpdateProductPrice -> dbo.Products @8",
            "dbo.usp_UpsertProduct -> dbo.Products @16",
            "dbo.vw_OrderSummary -> dbo.Customers @4,6,8",
            "dbo.vw_OrderSummary -> dbo.OrderLines @4,7",
            "dbo.vw_OrderSummary -> dbo.Orders @4,5,6,7,8",
            "dbo.vw_ProductCatalog -> dbo.Categories @4,6",
            "dbo.vw_ProductCatalog -> dbo.Products @4,5,6",
        ],
        R.Reads.Select(e => $"{e.ModuleId} -> {e.ObjectId} @{string.Join(",", e.Lines)}"));

    [SkippableFact]
    public void Writes_with_operation_and_columns() => Assert.Equal(
        [
            "audit.usp_LogOrderAction -> audit.OrderAudit Insert [Action, OrderId] @8",
            "dbo.usp_CancelOrder -> dbo.OrderLines Delete [] @8",
            "dbo.usp_CancelOrder -> dbo.Orders Update [Status] @7",
            "dbo.usp_CreateOrder -> dbo.OrderLines Insert [LineNumber, OrderId, ProductId, Quantity, UnitPrice] @16",
            "dbo.usp_CreateOrder -> dbo.Orders Insert [CustomerId, Total] @13",
            "dbo.usp_CreateOrder -> dbo.Products Update [StockQuantity] @19",
            "dbo.usp_DeleteCustomer -> dbo.Customers Delete [] @7",
            "dbo.usp_UpdateProductPrice -> dbo.Products Update [UnitPrice] @8",
            "dbo.usp_UpsertProduct -> dbo.Products Merge [CategoryId, Name, StockQuantity, UnitPrice] @14",
        ],
        R.Writes.Select(e => $"{e.ModuleId} -> {e.ObjectId} {e.Operation} [{string.Join(", ", e.Columns.Select(c => c[(c.LastIndexOf('.') + 1)..]))}] @{string.Join(",", e.Lines)}"));

    [SkippableFact]
    public void Calls() => Assert.Equal(
        [
            "dbo.usp_CancelOrder -> audit.usp_LogOrderAction Procedure @9",
            "dbo.usp_CreateOrder -> audit.usp_LogOrderAction Procedure @21",
        ],
        R.Calls.Select(e => $"{e.ModuleId} -> {e.TargetId} {e.TargetKind} @{string.Join(",", e.Lines)}"));

    [SkippableFact]
    public void Column_accesses() => Assert.Equal(
        [
            "audit.usp_LogOrderAction Write Insert audit.OrderAudit.Action",
            "audit.usp_LogOrderAction Write Insert audit.OrderAudit.OrderId",
            "dbo.fn_OrderTotal Read dbo.OrderLines.LineTotal",
            "dbo.fn_OrderTotal Read dbo.OrderLines.OrderId",
            "dbo.fn_ProductsInCategory Read dbo.Products.CategoryId",
            "dbo.fn_ProductsInCategory Read dbo.Products.Name",
            "dbo.fn_ProductsInCategory Read dbo.Products.ProductId",
            "dbo.fn_ProductsInCategory Read dbo.Products.UnitPrice",
            "dbo.usp_CancelOrder Read dbo.OrderLines.OrderId",
            "dbo.usp_CancelOrder Read dbo.Orders.OrderId",
            "dbo.usp_CancelOrder Write Update dbo.Orders.Status",
            "dbo.usp_CreateOrder Write Insert dbo.OrderLines.LineNumber",
            "dbo.usp_CreateOrder Write Insert dbo.OrderLines.OrderId",
            "dbo.usp_CreateOrder Write Insert dbo.OrderLines.ProductId",
            "dbo.usp_CreateOrder Write Insert dbo.OrderLines.Quantity",
            "dbo.usp_CreateOrder Write Insert dbo.OrderLines.UnitPrice",
            "dbo.usp_CreateOrder Write Insert dbo.Orders.CustomerId",
            "dbo.usp_CreateOrder Write Insert dbo.Orders.Total",
            "dbo.usp_CreateOrder Read dbo.Products.ProductId",
            "dbo.usp_CreateOrder Read dbo.Products.StockQuantity",
            "dbo.usp_CreateOrder Write Update dbo.Products.StockQuantity",
            "dbo.usp_CreateOrder Read dbo.Products.UnitPrice",
            "dbo.usp_DeleteCustomer Read dbo.Customers.CustomerId",
            "dbo.usp_DeleteCustomer Read dbo.Orders.CustomerId",
            "dbo.usp_GetCustomerOrderStats Read dbo.Customers.CustomerId",
            "dbo.usp_GetCustomerOrderStats Read dbo.Customers.Email",
            "dbo.usp_GetCustomerOrderStats Read dbo.OrderLines.OrderId",
            "dbo.usp_GetCustomerOrderStats Read dbo.Orders.CustomerId",
            "dbo.usp_GetCustomerOrderStats Read dbo.Orders.OrderId",
            "dbo.usp_GetCustomerOrderStats Read dbo.Orders.Total",
            "dbo.usp_GetProductById Read dbo.Products.CategoryId",
            "dbo.usp_GetProductById Read dbo.Products.Name",
            "dbo.usp_GetProductById Read dbo.Products.ProductId",
            "dbo.usp_GetProductById Read dbo.Products.StockQuantity",
            "dbo.usp_GetProductById Read dbo.Products.UnitPrice",
            "dbo.usp_UpdateProductPrice Read dbo.Products.ProductId",
            "dbo.usp_UpdateProductPrice Write Update dbo.Products.UnitPrice",
            "dbo.usp_UpsertProduct Write Merge dbo.Products.CategoryId",
            "dbo.usp_UpsertProduct Write Merge dbo.Products.Name",
            "dbo.usp_UpsertProduct Read dbo.Products.ProductId",
            "dbo.usp_UpsertProduct Write Merge dbo.Products.StockQuantity",
            "dbo.usp_UpsertProduct Write Merge dbo.Products.UnitPrice",
            "dbo.vw_OrderSummary Read dbo.Customers.CustomerId",
            "dbo.vw_OrderSummary Read dbo.Customers.Email",
            "dbo.vw_OrderSummary Read dbo.OrderLines.LineNumber",
            "dbo.vw_OrderSummary Read dbo.OrderLines.OrderId",
            "dbo.vw_OrderSummary Read dbo.Orders.CreatedAtUtc",
            "dbo.vw_OrderSummary Read dbo.Orders.CustomerId",
            "dbo.vw_OrderSummary Read dbo.Orders.OrderId",
            "dbo.vw_OrderSummary Read dbo.Orders.Status",
            "dbo.vw_OrderSummary Read dbo.Orders.Total",
            "dbo.vw_ProductCatalog Read dbo.Categories.CategoryId",
            "dbo.vw_ProductCatalog Read dbo.Categories.Name",
            "dbo.vw_ProductCatalog Read dbo.Products.CategoryId",
            "dbo.vw_ProductCatalog Read dbo.Products.Name",
            "dbo.vw_ProductCatalog Read dbo.Products.ProductId",
            "dbo.vw_ProductCatalog Read dbo.Products.StockQuantity",
            "dbo.vw_ProductCatalog Read dbo.Products.UnitPrice",
        ],
        R.ColumnAccesses.Select(c => $"{c.ModuleId} {c.Access}{(c.Operation is { } op ? " " + op : "")} {c.ColumnId}"));

    [SkippableFact]
    public void Cte_named_like_a_table_is_not_the_table()
    {
        // In usp_GetCustomerOrderStats, "FROM Orders" (line 18) is the CTE; dbo.Orders is read only inside the CTE and EXISTS.
        var read = Assert.Single(R.Reads, e => e.ModuleId == "dbo.usp_GetCustomerOrderStats" && e.ObjectId == "dbo.Orders");
        Assert.DoesNotContain(18, read.Lines);
        Assert.DoesNotContain(R.Diagnostics, d => d.Location?.Path == "dbo.usp_GetCustomerOrderStats");
    }

    [SkippableFact]
    public void Which_modules_affect_a_column()
        => Assert.Equal(
            ["dbo.usp_CreateOrder Update", "dbo.usp_UpsertProduct Merge"],
            R.ColumnAccesses.Where(c => c.ColumnId == "dbo.Products.StockQuantity" && c.Access == ColumnAccessKind.Write)
                .Select(c => $"{c.ModuleId} {c.Operation}"));

    [SkippableFact]
    public void Dynamic_sql_is_reported_never_guessed()
    {
        var r = R;
        var module = Assert.Single(r.Modules, m => m.ModuleId == "dbo.usp_SearchProducts");
        Assert.Equal(Analyzability.Partial, module.Analyzability);
        Assert.Equal([12], module.DynamicSqlLines);
        Assert.DoesNotContain(r.Reads, e => e.ModuleId == module.ModuleId); // dbo.Products is only inside the string
        Assert.DoesNotContain(r.Calls, e => e.ModuleId == module.ModuleId);
        var diagnostic = Assert.Single(r.Diagnostics);
        Assert.Equal((DiagnosticCodes.DynamicSql, "dbo.usp_SearchProducts", 12), (diagnostic.Code, diagnostic.Location!.Path, diagnostic.Location.StartLine));
    }

    [SkippableFact]
    public void Cross_check_with_sys_sql_expression_dependencies_fully_agrees()
    {
        var r = R;
        Assert.Equal(23, r.DependencyCheck.Count);
        Assert.All(r.DependencyCheck, c => Assert.Equal(DependencyAgreement.Agree, c.Agreement));
        Assert.Equal(
            fixture.Inventory.Dependencies.Select(x => $"{x.ReferencingId} -> {x.ReferencedId}"),
            r.DependencyCheck.Select(c => $"{c.ModuleId} -> {c.ReferencedId}"));
    }
}
