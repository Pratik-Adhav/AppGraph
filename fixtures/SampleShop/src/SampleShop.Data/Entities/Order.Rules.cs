namespace SampleShop.Data.Entities;

public sealed partial class Order
{
    public bool CanBeCancelled() => Status is OrderStatus.Pending or OrderStatus.Paid;
}
