using Microsoft.EntityFrameworkCore;

namespace SampleShop.Data.Ef;

public sealed class CatalogRepository
{
    private readonly SampleShopDbContext _db;

    public CatalogRepository(SampleShopDbContext db) => _db = db;

    public Task<List<Category>> GetCategoriesAsync()
        => _db.Categories.OrderBy(c => c.Name).ToListAsync();

    public async Task AddCategoryAsync(string name)
    {
        _db.Categories.Add(new Category { Name = name });
        await _db.SaveChangesAsync();
    }

    public Task<int> RenameCustomerAsync(int customerId, string fullName)
        => _db.People
            .Where(c => c.CustomerId == customerId)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.FullName, fullName));

    public Task<List<OrderAuditEntry>> GetAuditTrailAsync(int orderId)
        => _db.AuditEntries
            .FromSql($"SELECT AuditId, OrderId, Action, ChangedAtUtc FROM audit.OrderAudit WHERE OrderId = {orderId}")
            .ToListAsync();

    public Task<int> DeleteCustomerAsync(int customerId)
        => _db.Database.ExecuteSqlAsync($"EXEC dbo.usp_DeleteCustomer @customerId = {customerId}");

    // The ORDER BY clause is concatenated at run time: not analyzable (and an injection risk).
    public Task<List<Customer>> SearchCustomersAsync(string orderBy)
        => _db.People.FromSqlRaw("SELECT * FROM dbo.Customers ORDER BY " + orderBy).ToListAsync();
}
