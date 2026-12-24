using EventTracking.Api.Data;
using EventTracking.Api.DTOs;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventTracking.Api.Services;

public sealed class ApplicationService(EventTrackingDbContext db) : IApplicationService
{
    private static readonly System.Linq.Expressions.Expression<Func<Entities.Application, ApplicationResponse>>
        Projection = a => new(a.Id, a.Name, a.Code, a.IsActive, a.CreatedAt);

    public async Task<ApplicationResponse?> CreateAsync(CreateApplicationRequest request, CancellationToken ct)
    {
        var application = new Entities.Application
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Code = request.Code.ToLowerInvariant(),
            IsActive = request.IsActive,
            CreatedAt = DateTimeOffset.UtcNow
        };

        db.Applications.Add(application);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "ix_applications_code" })
        {
            return null;
        }

        return new(application.Id, application.Name, application.Code, application.IsActive, application.CreatedAt);
    }

    public Task<List<ApplicationResponse>> ListAsync(bool? isActive, CancellationToken ct)
    {
        var query = db.Applications.AsNoTracking();
        if (isActive.HasValue) query = query.Where(a => a.IsActive == isActive.Value);
        return query.OrderBy(a => a.Name).ThenBy(a => a.Code)
            .Select(Projection)
            .ToListAsync(ct);
    }

    public Task<ApplicationResponse?> GetAsync(string code, CancellationToken ct)
    {
        var normalized = code.Trim().ToLowerInvariant();
        return db.Applications.AsNoTracking().Where(a => a.Code == normalized)
            .Select(Projection)
            .SingleOrDefaultAsync(ct);
    }
}
