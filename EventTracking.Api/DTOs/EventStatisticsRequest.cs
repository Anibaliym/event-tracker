using System.ComponentModel.DataAnnotations;

namespace EventTracking.Api.DTOs;

public sealed class EventStatisticsRequest : EventFilters
{
    /// <summary>Obligatorio: day, month, eventType, path, referrer, browser, deviceType u operatingSystem.</summary>
    [Required]
    public string GroupBy { get; init; } = string.Empty;

    /// <summary>Máximo de grupos entre 1 y 500. Predeterminado: 100.</summary>
    [Range(1, 500)]
    public int Limit { get; init; } = 100;
}
