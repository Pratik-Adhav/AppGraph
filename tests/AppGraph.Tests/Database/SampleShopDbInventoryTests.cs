using AppGraph.Core.Database;

namespace AppGraph.Tests.Database;

/// <summary>Stage 3a: the SampleShopDb inventory must match fixtures/SampleShop/EXPECTED.md ("Database (Layer 3a)") exactly.</summary>
[Collection(DatabaseCollection.Name)]
public class SampleShopDbInventoryTests(DatabaseFixture fixture)
{
    private DatabaseInventory Db
    {
        get
        {
            Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
            return fixture.Inventory;
        }
    }

    [SkippableFact]
    public void Database_and_schemas()
    {
        Assert.Equal("SampleShopDb", Db.DatabaseName);
        Assert.Equal(["audit", "dbo"], Db.Schemas);
    }

    [SkippableFact]
    public void Tables_in_id_order()
        => Assert.Equal(
            ["audit.OrderAudit", "dbo.Categories", "dbo.Customers", "dbo.OrderLines", "dbo.Orders", "dbo.Products"],
            Db.Tables.Select(t => t.Id));

    /// <summary>ordinal id type nullability [identity(seed,increment)] [AS computed] [DEFAULT definition constraint].</summary>
    [SkippableFact]
    public void Table_columns() => Assert.Equal(
        [
            "1 audit.OrderAudit.AuditId bigint NOT NULL identity(1,1)",
            "2 audit.OrderAudit.OrderId int NOT NULL",
            "3 audit.OrderAudit.Action nvarchar(20) NOT NULL",
            "4 audit.OrderAudit.ChangedAtUtc datetime2(3) NOT NULL DEFAULT (sysutcdatetime()) DF_OrderAudit_ChangedAtUtc",
            "1 dbo.Categories.CategoryId int NOT NULL identity(1,1)",
            "2 dbo.Categories.Name nvarchar(100) NOT NULL",
            "1 dbo.Customers.CustomerId int NOT NULL identity(1,1)",
            "2 dbo.Customers.Email nvarchar(256) NOT NULL",
            "3 dbo.Customers.FullName nvarchar(200) NOT NULL",
            "4 dbo.Customers.Phone varchar(30) NULL",
            "5 dbo.Customers.CreatedAtUtc datetime2(7) NOT NULL DEFAULT (sysutcdatetime()) DF_Customers_CreatedAtUtc",
            "1 dbo.OrderLines.OrderId int NOT NULL",
            "2 dbo.OrderLines.LineNumber int NOT NULL",
            "3 dbo.OrderLines.ProductId int NOT NULL",
            "4 dbo.OrderLines.Quantity int NOT NULL",
            "5 dbo.OrderLines.UnitPrice decimal(18,2) NOT NULL",
            "6 dbo.OrderLines.LineTotal decimal(29,2) NULL AS ([Quantity]*[UnitPrice])",
            "1 dbo.Orders.OrderId int NOT NULL identity(1,1)",
            "2 dbo.Orders.CustomerId int NOT NULL",
            "3 dbo.Orders.CreatedAtUtc datetime2(7) NOT NULL DEFAULT (sysutcdatetime()) DF_Orders_CreatedAtUtc",
            "4 dbo.Orders.Total decimal(18,2) NOT NULL",
            "5 dbo.Orders.Status int NOT NULL DEFAULT ((0)) DF_Orders_Status",
            "6 dbo.Orders.Notes nvarchar(max) NULL",
            "1 dbo.Products.ProductId int NOT NULL identity(1,1)",
            "2 dbo.Products.CategoryId int NOT NULL",
            "3 dbo.Products.Name nvarchar(200) NOT NULL",
            "4 dbo.Products.UnitPrice decimal(18,2) NOT NULL",
            "5 dbo.Products.StockQuantity int NOT NULL DEFAULT ((0)) DF_Products_StockQuantity",
            "6 dbo.Products.RowVersion rowversion NOT NULL",
        ],
        Db.Tables.SelectMany(t => t.Columns).Select(Column));

    [SkippableFact]
    public void Primary_and_unique_keys() => Assert.Equal(
        [
            "audit.OrderAudit PK audit.PK_OrderAudit CLUSTERED (AuditId)",
            "dbo.Categories PK dbo.PK_Categories CLUSTERED (CategoryId)",
            "dbo.Categories UQ dbo.UQ_Categories_Name NONCLUSTERED (Name)",
            "dbo.Customers PK dbo.PK_Customers CLUSTERED (CustomerId)",
            "dbo.Customers UQ dbo.UQ_Customers_Email NONCLUSTERED (Email)",
            "dbo.OrderLines PK dbo.PK_OrderLines CLUSTERED (OrderId,LineNumber)",
            "dbo.Orders PK dbo.PK_Orders CLUSTERED (OrderId)",
            "dbo.Products PK dbo.PK_Products CLUSTERED (ProductId)",
        ],
        Db.Tables.SelectMany(t => new[] { (Kind: "PK", Key: t.PrimaryKey!) }.Concat(t.UniqueConstraints.Select(u => (Kind: "UQ", Key: u)))
            .Select(k => $"{t.Id} {k.Kind} {k.Key.Id} {(k.Key.IsClustered ? "CLUSTERED" : "NONCLUSTERED")} ({string.Join(",", k.Key.Columns)})")));

    [SkippableFact]
    public void Foreign_keys() => Assert.Equal(
        [
            "dbo.FK_OrderLines_Orders dbo.OrderLines(OrderId) -> dbo.Orders(OrderId) ON DELETE CASCADE ON UPDATE NO_ACTION",
            "dbo.FK_OrderLines_Products dbo.OrderLines(ProductId) -> dbo.Products(ProductId) ON DELETE NO_ACTION ON UPDATE NO_ACTION",
            "dbo.FK_Orders_Customers dbo.Orders(CustomerId) -> dbo.Customers(CustomerId) ON DELETE NO_ACTION ON UPDATE NO_ACTION",
            "dbo.FK_Products_Categories dbo.Products(CategoryId) -> dbo.Categories(CategoryId) ON DELETE NO_ACTION ON UPDATE NO_ACTION",
        ],
        Db.ForeignKeys.Select(f =>
            $"{f.Id} {f.FromTableId}({string.Join(",", f.Columns.Select(c => c.FromColumn))}) -> {f.ToTableId}({string.Join(",", f.Columns.Select(c => c.ToColumn))}) " +
            $"ON DELETE {f.OnDelete} ON UPDATE {f.OnUpdate}"));

    [SkippableFact]
    public void Foreign_keys_are_enforced_and_explicitly_named()
        => Assert.All(Db.ForeignKeys, f => Assert.False(f.IsDisabled || f.IsNotTrusted || f.IsSystemNamed, f.Id));

    [SkippableFact]
    public void Views_and_their_columns()
    {
        Assert.Equal(["dbo.vw_OrderSummary", "dbo.vw_ProductCatalog"], Db.Views.Select(v => v.Id));
        Assert.All(Db.Views, v => Assert.False(v.IsSchemaBound));
        Assert.Equal(
            [
            "1 dbo.vw_OrderSummary.OrderId int NOT NULL",
            "2 dbo.vw_OrderSummary.Email nvarchar(256) NOT NULL",
            "3 dbo.vw_OrderSummary.CreatedAtUtc datetime2(7) NOT NULL",
            "4 dbo.vw_OrderSummary.Status int NOT NULL",
            "5 dbo.vw_OrderSummary.LineCount int NULL",
            "6 dbo.vw_OrderSummary.Total decimal(18,2) NOT NULL",
            "1 dbo.vw_ProductCatalog.ProductId int NOT NULL",
            "2 dbo.vw_ProductCatalog.ProductName nvarchar(200) NOT NULL",
            "3 dbo.vw_ProductCatalog.CategoryName nvarchar(100) NOT NULL",
            "4 dbo.vw_ProductCatalog.UnitPrice decimal(18,2) NOT NULL",
            "5 dbo.vw_ProductCatalog.StockQuantity int NOT NULL",
            ],
            Db.Views.SelectMany(v => v.Columns).Select(Column));
    }

    [SkippableFact]
    public void Procedures_and_parameters() => Assert.Equal(
        [
            "audit.usp_LogOrderAction(@orderId int, @action nvarchar(20))",
            "dbo.usp_CancelOrder(@orderId int)",
            "dbo.usp_CreateOrder(@customerId int, @productId int, @quantity int, @total decimal(18,2))",
            "dbo.usp_DeleteCustomer(@customerId int)",
            "dbo.usp_GetCustomerOrderStats(@minOrders int)",
            "dbo.usp_GetProductById(@productId int)",
            "dbo.usp_SearchProducts(@sortColumn sysname, @descending bit, @nameFilter nvarchar(100))",
            "dbo.usp_UpdateProductPrice(@productId int, @newPrice decimal(18,2))",
            "dbo.usp_UpsertProduct(@productId int, @categoryId int, @name nvarchar(200), @unitPrice decimal(18,2), @stock int, @resultId int OUTPUT)",
        ],
        Db.Procedures.Select(p => $"{p.Id}({string.Join(", ", p.Parameters.Select(x => $"{x.Name} {x.DataType}{(x.IsOutput ? " OUTPUT" : "")}"))})"));

    [SkippableFact]
    public void Functions_parameters_return_types_and_columns() => Assert.Equal(
        [
            "dbo.fn_OrderTotal(@orderId int) Scalar RETURNS decimal(18,2)",
            "dbo.fn_ProductsInCategory(@categoryId int) InlineTableValued RETURNS TABLE",
            "  1 dbo.fn_ProductsInCategory.ProductId int NOT NULL",
            "  2 dbo.fn_ProductsInCategory.Name nvarchar(200) NOT NULL",
            "  3 dbo.fn_ProductsInCategory.UnitPrice decimal(18,2) NOT NULL",
        ],
        Db.Functions.SelectMany(f => new[] { $"{f.Id}({string.Join(", ", f.Parameters.Select(x => $"{x.Name} {x.DataType}"))}) {f.Kind} RETURNS {f.ReturnType}" }
            .Concat(f.Columns.Select(c => "  " + Column(c)))));

    /// <summary>
    /// Object-level sys.sql_expression_dependencies. dbo.usp_SearchProducts has none: its only table reference is inside
    /// dynamic SQL, and SQL Server does not record references to system objects (sys.sp_executesql).
    /// </summary>
    [SkippableFact]
    public void Dependencies() => Assert.Equal(
        [
            "audit.usp_LogOrderAction -> audit.OrderAudit",
            "dbo.fn_OrderTotal -> dbo.OrderLines",
            "dbo.fn_ProductsInCategory -> dbo.Products",
            "dbo.usp_CancelOrder -> audit.usp_LogOrderAction",
            "dbo.usp_CancelOrder -> dbo.OrderLines",
            "dbo.usp_CancelOrder -> dbo.Orders",
            "dbo.usp_CreateOrder -> audit.usp_LogOrderAction",
            "dbo.usp_CreateOrder -> dbo.OrderLines",
            "dbo.usp_CreateOrder -> dbo.Orders",
            "dbo.usp_CreateOrder -> dbo.Products",
            "dbo.usp_DeleteCustomer -> dbo.Customers",
            "dbo.usp_DeleteCustomer -> dbo.Orders",
            "dbo.usp_GetCustomerOrderStats -> dbo.Customers",
            "dbo.usp_GetCustomerOrderStats -> dbo.OrderLines",
            "dbo.usp_GetCustomerOrderStats -> dbo.Orders",
            "dbo.usp_GetProductById -> dbo.Products",
            "dbo.usp_UpdateProductPrice -> dbo.Products",
            "dbo.usp_UpsertProduct -> dbo.Products",
            "dbo.vw_OrderSummary -> dbo.Customers",
            "dbo.vw_OrderSummary -> dbo.OrderLines",
            "dbo.vw_OrderSummary -> dbo.Orders",
            "dbo.vw_ProductCatalog -> dbo.Categories",
            "dbo.vw_ProductCatalog -> dbo.Products",
        ],
        Db.Dependencies.Select(x => $"{x.ReferencingId} -> {x.ReferencedId}"));

    [SkippableFact]
    public void Dependencies_are_resolved_schema_qualified_and_local()
        => Assert.All(Db.Dependencies, x =>
        {
            Assert.Equal(x.ReferencedId, x.ReferencedName); // written schema-qualified, resolved in this database
            Assert.Equal("OBJECT_OR_COLUMN", x.ReferencedClass);
            Assert.False(x.IsCallerDependent || x.IsAmbiguous || x.IsCrossDatabase, x.ReferencingId);
        });

    [SkippableFact]
    public void No_diagnostics() => Assert.Empty(Db.Diagnostics);

    [SkippableFact]
    public void Two_reads_produce_identical_inventories()
    {
        Skip.If(fixture.SkipReason is not null, fixture.SkipReason);
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(fixture.Inventory), System.Text.Json.JsonSerializer.Serialize(fixture.SecondRun));
    }

    private static string Column(DbColumn c)
    {
        var parts = new List<string> { $"{c.Ordinal} {c.Id} {c.DataType} {(c.IsNullable ? "NULL" : "NOT NULL")}" };
        if (c.Identity is { } identity)
            parts.Add($"identity({identity.Seed},{identity.Increment})");
        if (c.ComputedDefinition is { } computed)
            parts.Add($"AS {computed}" + (c.IsPersisted ? " PERSISTED" : ""));
        if (c.DefaultDefinition is { } @default)
            parts.Add($"DEFAULT {@default} {c.DefaultConstraintName}");
        return string.Join(" ", parts);
    }
}
