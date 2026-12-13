using System.Data;
using Microsoft.Data.SqlClient;

namespace SampleShop.Data.Ado;

public sealed class OrderAdminCommands
{
    private const string CancelProcedure = "dbo.usp_CancelOrder";

    private readonly string _connectionString;

    public OrderAdminCommands(string connectionString) => _connectionString = connectionString;

    public async Task CancelAsync(int orderId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand(CancelProcedure, connection) { CommandType = CommandType.StoredProcedure };
        command.Parameters.AddWithValue("@orderId", orderId);
        await connection.OpenAsync();
        await command.ExecuteNonQueryAsync();
    }

    public async Task<int> CountOrdersAsync(int customerId)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM dbo.Orders WHERE CustomerId = @customerId";
        command.Parameters.AddWithValue("@customerId", customerId);
        await connection.OpenAsync();
        return (int)(await command.ExecuteScalarAsync())!;
    }

    // The table name is built at run time: not analyzable.
    public async Task<int> PurgeAsync(string tableSuffix)
    {
        await using var connection = new SqlConnection(_connectionString);
        await using var command = new SqlCommand("DELETE FROM dbo.Orders_" + tableSuffix + " WHERE Status = 3", connection);
        await connection.OpenAsync();
        return await command.ExecuteNonQueryAsync();
    }
}
