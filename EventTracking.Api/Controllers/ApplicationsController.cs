using EventTracking.Api.Authentication;
using EventTracking.Api.DTOs;
using EventTracking.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace EventTracking.Api.Controllers;

[ApiController]
[Authorize(Policy = AdminApiKeyHandler.Policy)]
[Route("api/applications")]
public sealed class ApplicationsController(IApplicationService service) : ControllerBase
{
    /// <summary>Registrar una aplicación</summary>
    /// <remarks>
    /// Requiere X-Admin-Api-Key. El código se guarda en minúsculas y debe ser único.
    /// La respuesta incluye la ubicación del recurso en Location.
    ///
    ///     POST /api/applications
    ///     {"name":"Mi tienda","code":"mi-tienda","isActive":true}
    /// </remarks>
    [HttpPost]
    [ProducesResponseType<ApplicationResponse>(201)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(409)]
    [ProducesResponseType<ProblemDetails>(413)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<ApplicationResponse>> Create(CreateApplicationRequest request, CancellationToken ct)
    {
        var item = await service.CreateAsync(request, ct);
        if (item is null)
            return Problem(statusCode: 409, title: "Ya existe una aplicación con ese código.");

        return CreatedAtAction(nameof(Get), new { code = item.Code }, item);
    }

    /// <summary>Listar aplicaciones</summary>
    /// <remarks>
    /// Ordena por nombre. Sin filtro incluye activas e inactivas. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/applications?isActive=true
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     [{"id":"82a70223-321b-42e8-97f8-090a9a195975","name":"Portfolio","code":"portfolio","isActive":true,"createdAt":"2026-01-01T00:00:00Z"}]
    /// </remarks>
    /// <param name="isActive">Opcional. true o false. Sin valor incluye ambas.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [HttpGet]
    [ProducesResponseType<List<ApplicationResponse>>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<List<ApplicationResponse>>> List([FromQuery] bool? isActive, CancellationToken ct)
        => Ok(await service.ListAsync(isActive, ct));

    /// <summary>Consultar aplicación</summary>
    /// <remarks>
    /// Busca por código normalizado, incluso si está inactiva. Requiere X-Admin-Api-Key.
    ///
    ///     GET /api/applications/portfolio
    ///
    /// Ejemplo de respuesta 200
    ///
    ///     {"id":"82a70223-321b-42e8-97f8-090a9a195975","name":"Portfolio","code":"portfolio","isActive":true,"createdAt":"2026-01-01T00:00:00Z"}
    /// </remarks>
    /// <param name="code">Código obligatorio, por ejemplo portfolio.</param>
    /// <param name="ct">Cancelación de la solicitud.</param>
    [HttpGet("{code}")]
    [ProducesResponseType<ApplicationResponse>(200)]
    [ProducesResponseType<ProblemDetails>(400)]
    [ProducesResponseType<ProblemDetails>(401)]
    [ProducesResponseType<ProblemDetails>(404)]
    [ProducesResponseType<ProblemDetails>(429)]
    [ProducesResponseType<ProblemDetails>(500)]
    public async Task<ActionResult<ApplicationResponse>> Get(string code, CancellationToken ct)
    {
        var item = await service.GetAsync(code, ct);
        return item is null ? Problem(statusCode: 404) : Ok(item);
    }
}
