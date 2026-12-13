using SampleShop.Data;
using SampleShop.Data.Entities;

namespace SampleShop.Services;

public sealed class OrderService : IOrderService
{
    private readonly IOrderRepository _orders;
    private readonly IProductRepository _products;
    private readonly IPricingService _pricing;

    public OrderService(IOrderRepository orders, IProductRepository products, IPricingService pricing)
    {
        _orders = orders;
        _products = products;
        _pricing = pricing;
    }

    public Task<Order?> GetOrderAsync(int orderId) => _orders.GetByIdAsync(orderId);

    public async Task<int> PlaceOrderAsync(int customerId, int productId, int quantity)
    {
        var product = await _products.GetByIdAsync(productId)
            ?? throw new ProductNotFoundException(productId);

        if (product.StockQuantity < quantity)
            throw new InvalidOperationException($"Insufficient stock for product {productId}.");

        var total = _pricing.CalculateTotal(product.UnitPrice, quantity);
        return await _orders.CreateAsync(customerId, productId, quantity, total);
    }
}
