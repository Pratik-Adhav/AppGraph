using SampleShop.Data;
using SampleShop.Data.Entities;

namespace SampleShop.Services;

public sealed class ProductService : IProductService
{
    private readonly IProductRepository _products;

    public ProductService(IProductRepository products) => _products = products;

    public Task<IReadOnlyList<Product>> GetProductsAsync() => _products.GetAllAsync();

    public Task<Product?> GetProductAsync(int productId) => _products.GetByIdAsync(productId);
}
