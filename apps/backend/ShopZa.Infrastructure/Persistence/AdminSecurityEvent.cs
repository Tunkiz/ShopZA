namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminSecurityEvent
{
    public Guid Id { get; set; }
    public Guid ActorId { get; set; }
    public string Event { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}
