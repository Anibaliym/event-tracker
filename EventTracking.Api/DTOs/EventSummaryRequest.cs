namespace EventTracking.Api.DTOs;

public class EventSummaryRequest
{
    /// <summary>Código exacto normalizado. Si se omite, incluye todas las aplicaciones.</summary>
    public string? ApplicationCode { get; init; }

    /// <summary>Inicio inclusivo ISO 8601. Ejemplo: 2026-01-01. Sin zona se interpreta en UTC.</summary>
    public string? From { get; init; }

    /// <summary>Fin exclusivo ISO 8601, posterior a from. Ejemplo: 2027-01-01T00:00:00Z.</summary>
    public string? To { get; init; }
}

public abstract class EventFilters : EventSummaryRequest
{
    /// <summary>Tipo exacto normalizado, por ejemplo page_view.</summary>
    public string? EventType { get; init; }
    /// <summary>Ruta exacta guardada, sin consulta ni fragmento.</summary>
    public string? Path { get; init; }
}
