namespace SampleShop.Data.Entities;

public sealed partial class Order
{
    public int OrderId { get; set; }
    public int CustomerId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public decimal Total { get; set; }
    public OrderStatus Status { get; set; }
}
