using Microsoft.EntityFrameworkCore;

namespace SampleShop.Data.Ef;

public sealed class SampleShopDbContext : DbContext
{
    public SampleShopDbContext(DbContextOptions<SampleShopDbContext> options) : base(options)
    {
    }

    public DbSet<Category> Categories { get; set; } = null!;

    public DbSet<Customer> People { get; set; } = null!;

    public DbSet<OrderAuditEntry> AuditEntries { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OrderAuditEntry>(entity =>
        {
            entity.ToTable("OrderAudit", "audit");
            entity.HasKey(e => e.AuditId);
        });
    }
}
