using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace EventTracking.Api.Authentication;

public sealed class AdminApiKeyHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger, UrlEncoder encoder, IConfiguration configuration)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string Policy = "AdminApiKey";
    public const string Header = "X-Admin-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.GetEndpoint()?.Metadata.GetOrderedMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>()
            .Any(policy => policy.Policy == Policy) != true)
            return Task.FromResult(AuthenticateResult.NoResult());

        Response.Headers.CacheControl = "no-store";
        var expected = configuration["AdminApiKey:Key"];
        if (string.IsNullOrWhiteSpace(expected) ||
            !Request.Headers.TryGetValue(Header, out var values) || values.Count != 1 ||
            !CryptographicOperations.FixedTimeEquals(Digest(expected), Digest(values[0]!)))
            return Task.FromResult(AuthenticateResult.NoResult());

        var identity = new ClaimsIdentity(Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
    }

    private static byte[] Digest(string key) => SHA256.HashData(Encoding.UTF8.GetBytes(key));

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = Policy;
        return Results.Problem(statusCode: 401, title: "Se requiere una clave administrativa válida.")
            .ExecuteAsync(Context);
    }
}
