namespace EventTracking.Api.DTOs;

public sealed record EventStatisticsResponse(string? ApplicationCode, string GroupBy, long TotalEvents,
    IReadOnlyList<EventStatisticsItem> Items);
