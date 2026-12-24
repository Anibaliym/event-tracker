namespace EventTracking.Api.DTOs;

public sealed record EventSummaryResponse(string? ApplicationCode, long TotalEvents, long PageViews,
    IReadOnlyList<EventTypeCount> EventsByType);

public sealed record EventTypeCount(string EventType, long Count);
