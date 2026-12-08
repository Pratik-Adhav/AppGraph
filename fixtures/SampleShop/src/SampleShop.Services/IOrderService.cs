using SampleShop.Data.Entities;

namespace SampleShop.Services;

public interface IOrderService
{
    Task<Order?> GetOrderAsync(int orderId);
    Task<int> PlaceOrderAsync(int customerId, int productId, int quantity);
}
