namespace SampleShop.Services;

public sealed class ProductNotFoundException : Exception
{
    public ProductNotFoundException(int productId)
        : base($"Product {productId} not found.")
        => ProductId = productId;

    public int ProductId { get; }
}
