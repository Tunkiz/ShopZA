namespace ShopZa.Infrastructure.Persistence;

public sealed class WebhookEvent
{
    public Guid Id { get; set; }
    public required string Provider { get; set; }
    public string? ProviderEventId { get; set; }
    public required string PayloadHash { get; set; }
    public required string EventType { get; set; }
    public required string Payload { get; set; }
    public DateTimeOffset ReceivedAt { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public string? ProcessingError { get; set; }
}
