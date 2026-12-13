using Microsoft.AspNetCore.Mvc;
using SampleShop.Data.Entities;
using SampleShop.Services;

namespace SampleShop.Api.Controllers;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController : ControllerBase
{
    private readonly IOrderService _orders;

    public OrdersController(IOrderService orders) => _orders = orders;

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Order>> GetById(int id)
    {
        var order = await _orders.GetOrderAsync(id);
        return order is null ? NotFound() : Ok(order);
    }

    [HttpPost]
    public async Task<ActionResult<int>> Place([FromBody] PlaceOrderRequest request)
    {
        var orderId = await _orders.PlaceOrderAsync(request.CustomerId, request.ProductId, request.Quantity);
        return CreatedAtAction(nameof(GetById), new { id = orderId }, orderId);
    }
}

public sealed record PlaceOrderRequest(int CustomerId, int ProductId, int Quantity);
