using System.ComponentModel.DataAnnotations;
using System.Text.Json;

namespace EventTracking.Api.DTOs;

public sealed class CreateEventRequest
{
    [Required]
    public required string ApplicationCode { get; init; }

    [Required]
    public required string EventType { get; init; }

    public Guid? SessionId { get; init; }
    public string? Path { get; init; }
    public string? Referrer { get; init; }
    public string? DeviceType { get; init; }
    public string? Browser { get; init; }
    public string? OperatingSystem { get; init; }
    public JsonElement? Metadata { get; init; }
}
