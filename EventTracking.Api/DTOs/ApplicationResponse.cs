namespace EventTracking.Api.DTOs;

public sealed record ApplicationResponse(Guid Id, string Name, string Code, bool IsActive, DateTimeOffset CreatedAt);
