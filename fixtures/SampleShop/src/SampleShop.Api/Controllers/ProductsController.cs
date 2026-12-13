using Microsoft.AspNetCore.Mvc;
using SampleShop.Data.Entities;
using SampleShop.Services;

namespace SampleShop.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class ProductsController : ControllerBase
{
    private readonly IProductService _products;

    public ProductsController(IProductService products) => _products = products;

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<Product>>> GetAll()
        => Ok(await _products.GetProductsAsync());

    [HttpGet("{id:int}")]
    public async Task<ActionResult<Product>> GetById(int id)
    {
        var product = await _products.GetProductAsync(id);
        return product is null ? NotFound() : Ok(product);
    }
}
