using System.Net;
using EventTracking.Api.DTOs;

namespace EventTracking.Api.Services;

public interface IEventService
{
    Task<bool> CreateAsync(CreateEventRequest request, IPAddress? ipAddress, CancellationToken cancellationToken);
    Task<PagedResponse<EventResponse>> ListAsync(EventQueryRequest request, CancellationToken ct);
    Task<EventResponse?> GetAsync(Guid id, CancellationToken ct);
    Task<EventSummaryResponse> SummaryAsync(EventSummaryRequest request, CancellationToken ct);
    Task<EventStatisticsResponse> StatisticsAsync(EventStatisticsRequest request, CancellationToken ct);
}
