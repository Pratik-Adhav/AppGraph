namespace SampleShop.Data.Ef;

// Fluent ToTable("OrderAudit", "audit") in SampleShopDbContext wins over the DbSet property name ("AuditEntries").
public sealed class OrderAuditEntry
{
    public long AuditId { get; set; }
    public int OrderId { get; set; }
    public string Action { get; set; } = "";
    public DateTime ChangedAtUtc { get; set; }
}
