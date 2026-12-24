using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq.Expressions;
using System.Text.Json;
using EventTracking.Api.DTOs;
using EventTracking.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventTracking.Api.Services;

public sealed partial class EventService
{
    private static string? Normalize(string? value) => value?.Trim().ToLowerInvariant();

    private static DateTimeOffset? ParseUtc(string? value)
    {
        if (value is null) return null;
        if (DateTimeOffset.TryParseExact(value,
            ["yyyy-MM-dd", "yyyy-MM-dd'T'HH:mmK", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK"],
            CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var date)) return date;

        throw new ValidationException("Utiliza fechas ISO 8601, por ejemplo 2026-01-01 o 2026-01-01T12:00:00Z.");
    }

    private IQueryable<Event> Filter(EventSummaryRequest request)
    {
        var query = db.Events.AsNoTracking();
        var code = Normalize(request.ApplicationCode);
        var from = ParseUtc(request.From);
        var to = ParseUtc(request.To);
        if (from >= to) throw new ValidationException("from debe ser anterior a to.");

        if (code != null) query = query.Where(e => e.Application.Code == code);
        if (from.HasValue) query = query.Where(e => e.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(e => e.CreatedAt < to.Value);
        if (request is EventFilters filters)
        {
            var type = Normalize(filters.EventType);
            if (type != null) query = query.Where(e => e.EventType == type);
            if (filters.Path != null) query = query.Where(e => e.Path == filters.Path);
        }
        return query;
    }

    private static JsonElement? ReadJson(string? json) =>
        json == null ? null : JsonSerializer.Deserialize<JsonElement>(json);

    private static IQueryable<EventResponse> Project(IQueryable<Event> query, bool includeIp, bool detail = false) =>
        query.Select(e => new EventResponse(e.Id, e.Application.Code, e.Application.Name,
            e.EventType, e.SessionId, e.Path, e.Referrer, e.DeviceType, e.Browser, e.OperatingSystem,
            ReadJson(e.Metadata), e.CreatedAt, includeIp && e.IpAddress != null ? e.IpAddress.ToString() : null,
            detail ? new ApplicationResponse(e.Application.Id, e.Application.Name, e.Application.Code,
                e.Application.IsActive, e.Application.CreatedAt) : null));

    public async Task<PagedResponse<EventResponse>> ListAsync(EventQueryRequest request, CancellationToken ct)
    {
        var query = Filter(request);
        if (request.SessionId.HasValue) query = query.Where(e => e.SessionId == request.SessionId);
        if (request.DeviceType != null) query = query.Where(e => e.DeviceType == request.DeviceType);
        if (request.Browser != null) query = query.Where(e => e.Browser == request.Browser);
        if (request.OperatingSystem != null) query = query.Where(e => e.OperatingSystem == request.OperatingSystem);
        if (request.Referrer != null) query = query.Where(e => e.Referrer == request.Referrer);

        var total = await query.LongCountAsync(ct);
        var offset = (long)(request.Page - 1) * request.PageSize;
        var pages = (total + request.PageSize - 1) / request.PageSize;
        if (offset >= total) return new([], request.Page, request.PageSize, total, pages);
        if (offset > int.MaxValue) throw new ValidationException("Página fuera del rango admitido.");
        var page = query.OrderByDescending(e => e.CreatedAt).ThenByDescending(e => e.Id)
            .Skip((int)offset).Take(request.PageSize);
        var items = await Project(page, request.IncludeIpAddress).ToListAsync(ct);
        return new(items, request.Page, request.PageSize, total, pages);
    }

    public Task<EventResponse?> GetAsync(Guid id, CancellationToken ct) =>
        Project(db.Events.AsNoTracking().Where(e => e.Id == id), includeIp: true, detail: true).SingleOrDefaultAsync(ct);

    public async Task<EventSummaryResponse> SummaryAsync(EventSummaryRequest request, CancellationToken ct)
    {
        var query = Filter(request);
        var totals = await query.GroupBy(e => 1)
            .Select(g => new { Total = g.LongCount(), Views = g.LongCount(e => e.EventType == "page_view") })
            .SingleOrDefaultAsync(ct);
        var types = await query.GroupBy(e => e.EventType)
            .OrderByDescending(g => g.LongCount()).ThenBy(g => g.Key)
            .Select(g => new EventTypeCount(g.Key, g.LongCount())).ToListAsync(ct);
        return new(Normalize(request.ApplicationCode), totals?.Total ?? 0, totals?.Views ?? 0, types);
    }

    public async Task<EventStatisticsResponse> StatisticsAsync(EventStatisticsRequest request, CancellationToken ct)
    {
        var query = Filter(request);
        List<EventStatisticsItem> items;
        if (request.GroupBy is "day" or "month")
        {
            var daily = request.GroupBy == "day";
            var groups = await query.GroupBy(e => new
                {
                    e.CreatedAt.UtcDateTime.Year,
                    e.CreatedAt.UtcDateTime.Month,
                    Day = daily ? e.CreatedAt.UtcDateTime.Day : 1
                })
                .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month).ThenBy(g => g.Key.Day)
                .Select(g => new { g.Key, Count = g.LongCount() }).Take(request.Limit).ToListAsync(ct);

            items = groups.Select(g => new EventStatisticsItem(
                new DateOnly(g.Key.Year, g.Key.Month, g.Key.Day)
                    .ToString(daily ? "yyyy-MM-dd" : "yyyy-MM", CultureInfo.InvariantCulture), g.Count)).ToList();
        }
        else
        {
            Expression<Func<Event, string?>> key = request.GroupBy switch
            {
                "eventType" => e => e.EventType,
                "path" => e => e.Path,
                "referrer" => e => e.Referrer,
                "browser" => e => e.Browser,
                "deviceType" => e => e.DeviceType,
                "operatingSystem" => e => e.OperatingSystem,
                _ => throw new ValidationException("groupBy no es válido.")
            };
            items = await query.GroupBy(key).OrderByDescending(g => g.LongCount()).ThenBy(g => g.Key)
                .Take(request.Limit).Select(g => new EventStatisticsItem(g.Key ?? "Sin información", g.LongCount()))
                .ToListAsync(ct);
        }
        return new(Normalize(request.ApplicationCode), request.GroupBy, await query.LongCountAsync(ct), items);
    }
}
