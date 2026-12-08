using SampleShop.Api.Endpoints;
using SampleShop.Data;
using SampleShop.Services;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("SampleShop")
    ?? throw new InvalidOperationException("Connection string 'SampleShop' is not configured.");

builder.Services.AddSingleton<IDbConnectionFactory>(new SqlConnectionFactory(connectionString));
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddSingleton<IPricingService, PricingService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOrderService, OrderService>();

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
app.MapControllers();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

var api = app.MapGroup("/api");
api.MapGet("/health", HealthEndpoints.GetHealth);
app.MapGet("/api/pricing/quote", (decimal unitPrice, int quantity, IPricingService pricing) => pricing.CalculateTotal(unitPrice, quantity));

app.Run();
