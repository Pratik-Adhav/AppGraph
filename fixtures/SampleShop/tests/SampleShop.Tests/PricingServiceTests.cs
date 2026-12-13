using SampleShop.Services;
using Xunit;

namespace SampleShop.Tests;

public class PricingServiceTests
{
    private readonly PricingService _sut = new();

    [Fact]
    public void Below_bulk_threshold_charges_full_price()
        => Assert.Equal(30.00m, _sut.CalculateTotal(10.00m, 3));

    [Fact]
    public void At_bulk_threshold_applies_discount()
        => Assert.Equal(90.00m, _sut.CalculateTotal(10.00m, 10));

    [Fact]
    public void Non_positive_quantity_throws()
        => Assert.Throws<ArgumentOutOfRangeException>(() => _sut.CalculateTotal(10.00m, 0));
}
