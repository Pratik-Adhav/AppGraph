using System.Data;
using Dapper;
using SampleShop.Data.Entities;

namespace SampleShop.Data;

public sealed class OrderRepository : RepositoryBase, IOrderRepository
{
    public OrderRepository(IDbConnectionFactory connections) : base(connections)
    {
    }

    public async Task<Order?> GetByIdAsync(int orderId)
    {
        using var connection = Connections.Create();
        return await connection.QuerySingleOrDefaultAsync<Order>(
            "SELECT OrderId, CustomerId, CreatedAtUtc, Total, Status FROM dbo.Orders WHERE OrderId = @orderId",
            new { orderId });
    }

    public async Task<int> CreateAsync(int customerId, int productId, int quantity, decimal total)
    {
        using var connection = Connections.Create();
        return await connection.ExecuteScalarAsync<int>(
            "dbo.usp_CreateOrder",
            new { customerId, productId, quantity, total },
            commandType: CommandType.StoredProcedure);
    }
}
