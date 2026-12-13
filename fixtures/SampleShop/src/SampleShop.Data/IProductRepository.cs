using SampleShop.Data.Entities;

namespace SampleShop.Data;

public interface IProductRepository : IRepository<Product, int>
{
    Task<IReadOnlyList<Product>> GetAllAsync();
}
