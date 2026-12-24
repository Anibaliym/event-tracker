using System.Net;
using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using EventTracking.Api.Data;
using EventTracking.Api.DTOs;
using EventTracking.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTracking.Api.Services;

public sealed partial class EventService(EventTrackingDbContext db, IConfiguration configuration) : IEventService
{
    public async Task<bool> CreateAsync(CreateEventRequest request, IPAddress? ipAddress, CancellationToken cancellationToken)
    {
        var code = request.ApplicationCode.Trim().ToLowerInvariant();
        var type = request.EventType.Trim().ToLowerInvariant();
        if (code.Length is 0 or > 50 || code.Contains('\0'))
            throw new ValidationException("ApplicationCode requiere entre 1 y 50 caracteres.");
        if (type.Length is 0 or > 50 || !Regex.IsMatch(type, "^[a-z0-9_]+$"))
            throw new ValidationException("EventType admite hasta 50 letras a-z, números y guiones bajos.");

        var path = NormalizePath(request.Path);
        if (type == "page_view" && path is null)
            throw new ValidationException("Path es obligatorio para page_view.");

        if (!configuration.GetValue<bool>("EventTracking:StoreIpAddress"))
            ipAddress = null;
        else if (ipAddress?.IsIPv4MappedToIPv6 == true)
            ipAddress = ipAddress.MapToIPv4();

        var item = new Event
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UtcNow,
            EventType = type,
            IpAddress = ipAddress,
            SessionId = request.SessionId,
            Path = CheckLength(path, 500, nameof(request.Path)),
            Referrer = CheckLength(Hostname(request.Referrer), 255, nameof(request.Referrer)),
            DeviceType = CheckLength(request.DeviceType, 30, nameof(request.DeviceType)),
            Browser = CheckLength(request.Browser, 50, nameof(request.Browser)),
            OperatingSystem = CheckLength(request.OperatingSystem, 50, nameof(request.OperatingSystem)),
            Metadata = ReadMetadata(request.Metadata)
        };

        var applicationId = await db.Applications
            .Where(a => a.Code == code && a.IsActive)
            .Select(a => (Guid?)a.Id)
            .SingleOrDefaultAsync(cancellationToken);
        if (applicationId is null)
            return false;

        item.ApplicationId = applicationId.Value;
        db.Events.Add(item);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (item.Metadata is not null &&
            ex.InnerException is PostgresException { SqlState: "22P05" or "22P02" or "22003" })
        {
            // jsonb limita los escapes Unicode y el rango de los números.
            throw new ValidationException("Metadata contiene valores incompatibles con JSONB.");
        }
        return true;
    }

    private static string? CheckLength(string? value, int max, string field)
    {
        if (value?.Length > max || value?.Contains('\0') == true)
            throw new ValidationException($"{field} debe ser texto válido de hasta {max} caracteres.");
        return value;
    }

    private static string? NormalizePath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var path = value.Trim();
        if (path.Any(char.IsControl) || path.Contains('\\') || path.StartsWith("//", StringComparison.Ordinal))
            throw new ValidationException("Path debe ser una ruta local o URL HTTP(S).");
        if (path.StartsWith('/'))
        {
            var end = path.IndexOfAny(['?', '#']);
            return end < 0 ? path : path[..end];
        }
        if (Uri.TryCreate(path, UriKind.Absolute, out var url) && url.Scheme is "http" or "https")
            return url.AbsolutePath;
        throw new ValidationException("Path debe comenzar con / o ser una URL HTTP(S).");
    }

    private static string? Hostname(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var source = value.Trim();
        if (!source.Contains("://", StringComparison.Ordinal))
            source = "https://" + source;

        if (!Uri.TryCreate(source, UriKind.Absolute, out var url) ||
            url.Scheme is not ("http" or "https") || url.HostNameType != UriHostNameType.Dns)
            throw new ValidationException("Referrer debe indicar un nombre de host válido sin dirección IP.");
        return url.Host;
    }

    private static string? ReadMetadata(JsonElement? metadata)
    {
        if (metadata is null) return null;
        if (metadata.Value.ValueKind != JsonValueKind.Object)
            throw new ValidationException("Metadata debe ser un objeto JSON.");

        var json = metadata.Value.GetRawText();
        if (Encoding.UTF8.GetByteCount(json) > 4096)
            throw new ValidationException("Metadata supera el límite de 4096 bytes.");

        return json;
    }
}
