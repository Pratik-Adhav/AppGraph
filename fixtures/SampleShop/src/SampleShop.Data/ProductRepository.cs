using System.Data;
using Dapper;
using SampleShop.Data.Entities;

namespace SampleShop.Data;

public sealed class ProductRepository : RepositoryBase, IProductRepository
{
    private const string ProductTable = "dbo.Products";
    private const string AdjustStockSql =
        "UPDATE " + ProductTable + " SET StockQuantity = StockQuantity + @delta WHERE ProductId = @productId";

    public ProductRepository(IDbConnectionFactory connections) : base(connections)
    {
    }

    public async Task<IReadOnlyList<Product>> GetAllAsync()
    {
        using var connection = Connections.Create();
        var rows = await connection.QueryAsync<Product>(
            "SELECT ProductId, Name, UnitPrice, StockQuantity FROM dbo.Products ORDER BY Name");
        return rows.ToList();
    }

    public async Task<Product?> GetByIdAsync(int productId)
    {
        using var connection = Connections.Create();
        return await connection.QuerySingleOrDefaultAsync<Product>(
            "SELECT ProductId, Name, UnitPrice, StockQuantity FROM dbo.Products WHERE ProductId = @productId",
            new { productId });
    }

    public async Task<int> AdjustStockAsync(int productId, int delta)
    {
        using var connection = Connections.Create();
        return await connection.ExecuteAsync(AdjustStockSql, new { productId, delta });
    }

    public async Task<IReadOnlyList<Product>> SearchAsync(string sortColumn, bool descending)
    {
        using var connection = Connections.Create();
        var rows = await connection.QueryAsync<Product>(
            "dbo.usp_SearchProducts",
            new { sortColumn, descending },
            commandType: CommandType.StoredProcedure);
        return rows.ToList();
    }
}
