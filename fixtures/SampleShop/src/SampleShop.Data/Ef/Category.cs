namespace SampleShop.Data.Ef;

// Mapped by convention: DbSet property name "Categories" -> dbo.Categories.
public sealed class Category
{
    public int CategoryId { get; set; }
    public string Name { get; set; } = "";
}
