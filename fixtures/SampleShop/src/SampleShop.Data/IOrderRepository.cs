using SampleShop.Data.Entities;

namespace SampleShop.Data;

public interface IOrderRepository : IRepository<Order, int>
{
    Task<int> CreateAsync(int customerId, int productId, int quantity, decimal total);
}
