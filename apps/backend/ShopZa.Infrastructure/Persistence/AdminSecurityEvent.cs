namespace ShopZa.Infrastructure.Persistence;

public sealed class AdminSecurityEvent
{
    public Guid Id { get; set; }
    public Guid ActorId { get; set; }
    public Guid? TargetId { get; set; }
    public string Event { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}
