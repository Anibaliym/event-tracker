using EventTracking.Api.DTOs;

namespace EventTracking.Api.Services;

public interface IApplicationService
{
    Task<ApplicationResponse?> CreateAsync(CreateApplicationRequest request, CancellationToken ct);
    Task<List<ApplicationResponse>> ListAsync(bool? isActive, CancellationToken ct);
    Task<ApplicationResponse?> GetAsync(string code, CancellationToken ct);
}
