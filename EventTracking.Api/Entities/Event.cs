using System.Net;

namespace EventTracking.Api.Entities;

public sealed class Event
{
    public Guid Id { get; set; }
    public Guid ApplicationId { get; set; }
    public required string EventType { get; set; }
    public IPAddress? IpAddress { get; set; }
    public Guid? SessionId { get; set; }
    public string? Path { get; set; }
    public string? Referrer { get; set; }
    public string? DeviceType { get; set; }
    public string? Browser { get; set; }
    public string? OperatingSystem { get; set; }
    public string? Metadata { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Application Application { get; set; } = null!;
}
