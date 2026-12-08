-- SampleShopDb: ground truth for AppGraph's database analysis (Layer 3).
-- Re-runnable: drops and recreates the database. Deploy with ./deploy.sh (see README.md).
-- Every constraint is named explicitly so that names (and therefore IDs) are identical on every deploy.
-- Each CREATE of a view/procedure/function is its own batch and starts the batch (section comments live in their own
-- comment-only batches), so sys.sql_modules.definition equals the batch text exactly.

USE master;
GO

IF DB_ID(N'SampleShopDb') IS NOT NULL
BEGIN
    ALTER DATABASE SampleShopDb SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE SampleShopDb;
END
GO

CREATE DATABASE SampleShopDb;
GO

USE SampleShopDb;
GO

CREATE SCHEMA audit AUTHORIZATION dbo;
GO

-- ------------------------------------------------------------------ tables

CREATE TABLE dbo.Categories
(
    CategoryId INT IDENTITY(1,1) NOT NULL,
    Name       NVARCHAR(100)     NOT NULL,
    CONSTRAINT PK_Categories PRIMARY KEY CLUSTERED (CategoryId),
    CONSTRAINT UQ_Categories_Name UNIQUE (Name)
);

CREATE TABLE dbo.Products
(
    ProductId     INT IDENTITY(1,1) NOT NULL,
    CategoryId    INT               NOT NULL,
    Name          NVARCHAR(200)     NOT NULL,
    UnitPrice     DECIMAL(18,2)     NOT NULL,
    StockQuantity INT               NOT NULL CONSTRAINT DF_Products_StockQuantity DEFAULT (0),
    RowVersion    ROWVERSION        NOT NULL,
    CONSTRAINT PK_Products PRIMARY KEY CLUSTERED (ProductId),
    CONSTRAINT FK_Products_Categories FOREIGN KEY (CategoryId) REFERENCES dbo.Categories (CategoryId)
);

CREATE TABLE dbo.Customers
(
    CustomerId   INT IDENTITY(1,1) NOT NULL,
    Email        NVARCHAR(256)     NOT NULL,
    FullName     NVARCHAR(200)     NOT NULL,
    Phone        VARCHAR(30)       NULL,
    CreatedAtUtc DATETIME2(7)      NOT NULL CONSTRAINT DF_Customers_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_Customers PRIMARY KEY CLUSTERED (CustomerId),
    CONSTRAINT UQ_Customers_Email UNIQUE (Email)
);

CREATE TABLE dbo.Orders
(
    OrderId      INT IDENTITY(1,1) NOT NULL,
    CustomerId   INT               NOT NULL,
    CreatedAtUtc DATETIME2(7)      NOT NULL CONSTRAINT DF_Orders_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
    Total        DECIMAL(18,2)     NOT NULL,
    Status       INT               NOT NULL CONSTRAINT DF_Orders_Status DEFAULT (0),
    Notes        NVARCHAR(MAX)     NULL,
    CONSTRAINT PK_Orders PRIMARY KEY CLUSTERED (OrderId),
    CONSTRAINT FK_Orders_Customers FOREIGN KEY (CustomerId) REFERENCES dbo.Customers (CustomerId)
);

CREATE TABLE dbo.OrderLines
(
    OrderId    INT           NOT NULL,
    LineNumber INT           NOT NULL,
    ProductId  INT           NOT NULL,
    Quantity   INT           NOT NULL,
    UnitPrice  DECIMAL(18,2) NOT NULL,
    LineTotal  AS (Quantity * UnitPrice),
    CONSTRAINT PK_OrderLines PRIMARY KEY CLUSTERED (OrderId, LineNumber),
    CONSTRAINT FK_OrderLines_Orders FOREIGN KEY (OrderId) REFERENCES dbo.Orders (OrderId) ON DELETE CASCADE,
    CONSTRAINT FK_OrderLines_Products FOREIGN KEY (ProductId) REFERENCES dbo.Products (ProductId)
);

CREATE TABLE audit.OrderAudit
(
    AuditId      BIGINT IDENTITY(1,1) NOT NULL,
    OrderId      INT                  NOT NULL,
    Action       NVARCHAR(20)         NOT NULL,
    ChangedAtUtc DATETIME2(3)         NOT NULL CONSTRAINT DF_OrderAudit_ChangedAtUtc DEFAULT (SYSUTCDATETIME()),
    CONSTRAINT PK_OrderAudit PRIMARY KEY CLUSTERED (AuditId)
);
GO

-- ------------------------------------------------------------------ views (comment-only batch)
GO

CREATE VIEW dbo.vw_ProductCatalog
AS
SELECT p.ProductId, p.Name AS ProductName, c.Name AS CategoryName, p.UnitPrice, p.StockQuantity
FROM dbo.Products AS p
INNER JOIN dbo.Categories AS c ON c.CategoryId = p.CategoryId;
GO

CREATE VIEW dbo.vw_OrderSummary
AS
SELECT o.OrderId, cu.Email, o.CreatedAtUtc, o.Status, COUNT(ol.LineNumber) AS LineCount, o.Total
FROM dbo.Orders AS o
INNER JOIN dbo.Customers AS cu ON cu.CustomerId = o.CustomerId
LEFT JOIN dbo.OrderLines AS ol ON ol.OrderId = o.OrderId
GROUP BY o.OrderId, cu.Email, o.CreatedAtUtc, o.Status, o.Total;
GO

-- ------------------------------------------------------------------ functions (comment-only batch)
GO

CREATE FUNCTION dbo.fn_OrderTotal (@orderId INT)
RETURNS DECIMAL(18,2)
AS
BEGIN
    RETURN (SELECT COALESCE(SUM(LineTotal), 0) FROM dbo.OrderLines WHERE OrderId = @orderId);
END
GO

CREATE FUNCTION dbo.fn_ProductsInCategory (@categoryId INT)
RETURNS TABLE
AS
RETURN
    SELECT ProductId, Name, UnitPrice
    FROM dbo.Products
    WHERE CategoryId = @categoryId;
GO

-- ------------------------------------------------------------------ procedures (comment-only batch)
GO

CREATE PROCEDURE audit.usp_LogOrderAction
    @orderId INT,
    @action  NVARCHAR(20)
AS
BEGIN
    SET NOCOUNT ON;
    INSERT INTO audit.OrderAudit (OrderId, Action) VALUES (@orderId, @action);
END
GO

CREATE PROCEDURE dbo.usp_CreateOrder
    @customerId INT,
    @productId  INT,
    @quantity   INT,
    @total      DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @unitPrice DECIMAL(18,2) = (SELECT UnitPrice FROM dbo.Products WHERE ProductId = @productId);

    INSERT INTO dbo.Orders (CustomerId, Total) VALUES (@customerId, @total);
    DECLARE @orderId INT = CAST(SCOPE_IDENTITY() AS INT);

    INSERT INTO dbo.OrderLines (OrderId, LineNumber, ProductId, Quantity, UnitPrice)
    VALUES (@orderId, 1, @productId, @quantity, @unitPrice);

    UPDATE dbo.Products SET StockQuantity = StockQuantity - @quantity WHERE ProductId = @productId;

    EXEC audit.usp_LogOrderAction @orderId = @orderId, @action = N'Created';

    SELECT @orderId;
END
GO

CREATE PROCEDURE dbo.usp_GetProductById
    @productId INT
AS
BEGIN
    SET NOCOUNT ON;
    SELECT ProductId, CategoryId, Name, UnitPrice, StockQuantity FROM dbo.Products WHERE ProductId = @productId;
END
GO

CREATE PROCEDURE dbo.usp_UpdateProductPrice
    @productId INT,
    @newPrice  DECIMAL(18,2)
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Products SET UnitPrice = @newPrice WHERE ProductId = @productId;
END
GO

CREATE PROCEDURE dbo.usp_CancelOrder
    @orderId INT
AS
BEGIN
    SET NOCOUNT ON;
    UPDATE dbo.Orders SET Status = 3 WHERE OrderId = @orderId;
    DELETE FROM dbo.OrderLines WHERE OrderId = @orderId;
    EXEC audit.usp_LogOrderAction @orderId, N'Cancelled';
END
GO

CREATE PROCEDURE dbo.usp_DeleteCustomer
    @customerId INT
AS
BEGIN
    SET NOCOUNT ON;
    DELETE FROM dbo.Customers
    WHERE CustomerId = @customerId
      AND NOT EXISTS (SELECT 1 FROM dbo.Orders WHERE CustomerId = @customerId);
END
GO

CREATE PROCEDURE dbo.usp_UpsertProduct
    @productId  INT,
    @categoryId INT,
    @name       NVARCHAR(200),
    @unitPrice  DECIMAL(18,2),
    @stock      INT = 0,
    @resultId   INT OUTPUT
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @ids TABLE (ProductId INT);

    MERGE dbo.Products AS target
    USING (SELECT @productId AS ProductId) AS source
        ON target.ProductId = source.ProductId
    WHEN MATCHED THEN
        UPDATE SET CategoryId = @categoryId, Name = @name, UnitPrice = @unitPrice, StockQuantity = @stock
    WHEN NOT MATCHED THEN
        INSERT (CategoryId, Name, UnitPrice, StockQuantity) VALUES (@categoryId, @name, @unitPrice, @stock)
    OUTPUT inserted.ProductId INTO @ids;

    SELECT @resultId = ProductId FROM @ids;
END
GO

CREATE PROCEDURE dbo.usp_SearchProducts
    @sortColumn SYSNAME,
    @descending BIT = 0,
    @nameFilter NVARCHAR(100) = NULL
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @sql NVARCHAR(MAX) =
        N'SELECT ProductId, Name, UnitPrice FROM dbo.Products WHERE (@nameFilter IS NULL OR Name LIKE @nameFilter + N''%'') ORDER BY '
        + QUOTENAME(@sortColumn) + CASE WHEN @descending = 1 THEN N' DESC' ELSE N' ASC' END;
    EXEC sys.sp_executesql @sql, N'@nameFilter NVARCHAR(100)', @nameFilter = @nameFilter;
END
GO

CREATE PROCEDURE dbo.usp_GetCustomerOrderStats
    @minOrders INT = 1
AS
BEGIN
    SET NOCOUNT ON;

    -- The CTE named Orders shadows dbo.Orders: the outer "FROM Orders" reads the CTE, not the table.
    WITH Orders AS
    (
        SELECT o.CustomerId, COUNT(*) AS OrderCount, SUM(o.Total) AS TotalSpent
        FROM dbo.Orders AS o
        GROUP BY o.CustomerId
    ),
    Ranked AS
    (
        SELECT CustomerId, OrderCount, TotalSpent, RANK() OVER (ORDER BY TotalSpent DESC) AS SpendRank
        FROM Orders
    )
    SELECT c.CustomerId, c.Email, r.OrderCount, r.TotalSpent, r.SpendRank
    FROM Ranked AS r
    INNER JOIN dbo.Customers AS c ON c.CustomerId = r.CustomerId
    WHERE r.OrderCount >= @minOrders
      AND EXISTS (SELECT 1
                  FROM dbo.OrderLines AS ol
                  INNER JOIN dbo.Orders AS o2 ON o2.OrderId = ol.OrderId
                  WHERE o2.CustomerId = c.CustomerId);
END
GO
