using SampleShop.Data.Entities;

namespace SampleShop.Services;

public sealed class PricingService : IPricingService
{
    public const int BulkThreshold = 10;
    public const decimal BulkDiscount = 0.10m;

    private static readonly PriceBreak[] Breaks = [new PriceBreak(BulkThreshold, BulkDiscount)];

    public decimal CalculateTotal(decimal unitPrice, int quantity)
    {
        if (quantity <= 0)
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");

        var gross = unitPrice * quantity;
        var discount = Breaks.Where(b => quantity >= b.MinQuantity).Select(b => b.Discount).DefaultIfEmpty(0m).Max();
        return discount == 0m ? gross : ApplyDiscount(gross, discount);

        static decimal ApplyDiscount(decimal amount, decimal rate) => Math.Round(amount * (1 - rate), 2);
    }

    public decimal CalculateTotal(Product product, int quantity) => CalculateTotal(product.UnitPrice, quantity);

    private readonly record struct PriceBreak(int MinQuantity, decimal Discount);
}
