namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminBootstrap
{
    public int Id { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
