using System.ComponentModel.DataAnnotations;

namespace EventTracking.Api.DTOs;

public sealed class CreateApplicationRequest
{
    [Required, MaxLength(100)]
    [RegularExpression(@"[^\x00]+")]
    public required string Name { get; init => field = value?.Trim() ?? string.Empty; }

    [Required, MaxLength(50)]
    [RegularExpression(@"[a-zA-Z0-9_-]+", ErrorMessage = "Code admite letras A-Z, números, guiones y guiones bajos.")]
    public required string Code { get; init => field = value?.Trim() ?? string.Empty; }

    /// <summary>Si se omite, la aplicación se crea activa.</summary>
    public bool IsActive { get; init; } = true;
}
