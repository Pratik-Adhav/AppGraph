using SampleShop.Data.Entities;

namespace SampleShop.Services;

public interface IProductService
{
    Task<IReadOnlyList<Product>> GetProductsAsync();
    Task<Product?> GetProductAsync(int productId);
}
