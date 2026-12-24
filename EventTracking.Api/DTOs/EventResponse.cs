using System.Text.Json;
using System.Text.Json.Serialization;

namespace EventTracking.Api.DTOs;

public sealed record EventResponse(
    Guid Id, string ApplicationCode, string ApplicationName, string EventType, Guid? SessionId,
    string? Path, string? Referrer, string? DeviceType, string? Browser, string? OperatingSystem,
    JsonElement? Metadata, DateTimeOffset CreatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? IpAddress,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ApplicationResponse? Application);
