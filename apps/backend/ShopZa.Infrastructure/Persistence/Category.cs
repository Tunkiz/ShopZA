namespace ShopZa.Infrastructure.Persistence;

public sealed class Category
{
    public Guid Id { get; set; }
    public Guid? ParentCategoryId { get; set; }
    public required string Name { get; set; }
    public string? Description { get; set; }
    public required string Slug { get; set; }
    public bool IsActive { get; set; }
    public int DisplayOrder { get; set; }
}
