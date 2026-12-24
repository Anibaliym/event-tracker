using System.ComponentModel.DataAnnotations;

namespace EventTracking.Api.DTOs;

public sealed class EventQueryRequest : EventFilters
{
    /// <summary>UUID exacto de la sesión.</summary>
    public Guid? SessionId { get; init; }
    /// <summary>Dispositivo exacto, por ejemplo desktop.</summary>
    public string? DeviceType { get; init; }
    /// <summary>Navegador exacto, por ejemplo Chrome.</summary>
    public string? Browser { get; init; }
    /// <summary>Sistema operativo exacto, por ejemplo macOS.</summary>
    public string? OperatingSystem { get; init; }
    /// <summary>Hostname exacto de origen.</summary>
    public string? Referrer { get; init; }

    /// <summary>Página desde 1. Predeterminado: 1.</summary>
    [Range(1, int.MaxValue)]
    public int Page { get; init; } = 1;
    /// <summary>Entre 1 y 100. Predeterminado: 50.</summary>
    [Range(1, 100)]
    public int PageSize { get; init; } = 50;
    /// <summary>Incluye la IP disponible. Predeterminado: false.</summary>
    public bool IncludeIpAddress { get; init; }
}
