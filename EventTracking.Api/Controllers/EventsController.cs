using EventTracking.Api.Authentication;
using Microsoft.AspNetCore.Authorization;
using EventTracking.Api.DTOs;
using EventTracking.Api.Services;
using Microsoft.AspNetCore.Mvc;

namespace EventTracking.Api.Controllers;

[ApiController]
[Route("api/events")]
public sealed class EventsController(IEventService service) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Registra un evento de una aplicación activa")]
    [EndpointDescription("ApplicationCode es público. EventType admite a-z, 0-9 y _. Para page_view se requiere Path. Metadata debe ser un objeto de hasta 4096 bytes. Máximo por solicitud: 16 KiB.")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(413)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<IActionResult> Create(CreateEventRequest request, CancellationToken cancellationToken)
    {
        if (!await service.CreateAsync(request, HttpContext.Connection.RemoteIpAddress, cancellationToken))
            return Problem(statusCode: 404, title: "Aplicación inexistente o inactiva.");

        return NoContent();
    }

    /// <summary>Consultar eventos</summary>
    /// <remarks>
    /// Filtros exactos combinables. Orden descendente por fecha e ID. IP opcional. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/events?applicationCode=portfolio&amp;page=1&amp;pageSize=50
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     {"items":[{"id":"05227719-abe2-497d-9cb6-5bc86a188776","applicationCode":"portfolio","applicationName":"Portfolio","eventType":"page_view","sessionId":null,"path":"/","referrer":null,"deviceType":null,"browser":null,"operatingSystem":null,"metadata":{"source":"demo"},"createdAt":"2026-01-01T00:00:00Z"}],"page":1,"pageSize":50,"totalItems":1,"totalPages":1}
    /// </remarks>
    /// <param name="request">Filtros de consulta.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [Authorize(Policy = AdminApiKeyHandler.Policy)]
    [HttpGet]
    [ProducesResponseType<PagedResponse<EventResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<PagedResponse<EventResponse>>> List([FromQuery] EventQueryRequest request, CancellationToken ct)
        => Ok(await service.ListAsync(request, ct));

    /// <summary>Consultar detalle de evento</summary>
    /// <remarks>
    /// Incluye la aplicación asociada y la IP disponible. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/events/05227719-abe2-497d-9cb6-5bc86a188776
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     {"id":"05227719-abe2-497d-9cb6-5bc86a188776","applicationCode":"portfolio","applicationName":"Portfolio","eventType":"page_view","sessionId":null,"path":"/","referrer":null,"deviceType":null,"browser":null,"operatingSystem":null,"metadata":{"source":"demo"},"createdAt":"2026-01-01T00:00:00Z","ipAddress":"192.0.2.1","application":{"id":"82a70223-321b-42e8-97f8-090a9a195975","name":"Portfolio","code":"portfolio","isActive":true,"createdAt":"2026-01-01T00:00:00Z"}}
    /// </remarks>
    /// <param name="id">UUID obligatorio del evento.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [Authorize(Policy = AdminApiKeyHandler.Policy)]
    [HttpGet("{id:guid}")]
    [ProducesResponseType<EventResponse>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<EventResponse>> Get(Guid id, CancellationToken ct)
    {
        var item = await service.GetAsync(id, ct);
        return item is null ? Problem(statusCode: 404) : Ok(item);
    }

    /// <summary>Resumir eventos</summary>
    /// <remarks>
    /// Cuenta visitas y tipos dinámicos en el rango UTC. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/events/summary?applicationCode=portfolio
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     {"applicationCode":"portfolio","totalEvents":1,"pageViews":1,"eventsByType":[{"eventType":"page_view","count":1}]}
    /// </remarks>
    /// <param name="request">Filtros de consulta.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [Authorize(Policy = AdminApiKeyHandler.Policy)]
    [HttpGet("summary")]
    [ProducesResponseType<EventSummaryResponse>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<EventSummaryResponse>> Summary([FromQuery] EventSummaryRequest request, CancellationToken ct)
        => Ok(await service.SummaryAsync(request, ct));

    /// <summary>Agrupar eventos</summary>
    /// <remarks>
    /// Fechas en orden UTC ascendente y categorías por frecuencia descendente. El total precede al límite. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/events/statistics?eventType=page_view&amp;groupBy=path
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     {"applicationCode":null,"groupBy":"path","totalEvents":1,"items":[{"value":"/","count":1}]}
    /// </remarks>
    /// <param name="request">Filtros de consulta.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [Authorize(Policy = AdminApiKeyHandler.Policy)]
    [HttpGet("statistics")]
    [ProducesResponseType<EventStatisticsResponse>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<EventStatisticsResponse>> Statistics([FromQuery] EventStatisticsRequest request, CancellationToken ct)
        => Ok(await service.StatisticsAsync(request, ct));
}
