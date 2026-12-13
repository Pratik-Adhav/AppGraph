using System.ComponentModel.DataAnnotations.Schema;

namespace SampleShop.Data.Ef;

// [Table] wins over the DbSet property name ("People").
[Table("Customers", Schema = "dbo")]
public sealed class Customer
{
    public int CustomerId { get; set; }
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
