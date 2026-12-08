namespace SampleShop.Services;

public interface IPricingService
{
    decimal CalculateTotal(decimal unitPrice, int quantity);
}
