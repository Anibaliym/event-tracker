using EventTracking.Api.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.OpenApi;
using System.ComponentModel.DataAnnotations;
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;
using System.Threading.RateLimiting;
using EventTracking.Api.Data;
using EventTracking.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsProduction())
{
    if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("EventTracking")))
        throw new InvalidOperationException("Falta configurar ConnectionStrings:EventTracking.");

    if (string.IsNullOrWhiteSpace(builder.Configuration["AdminApiKey:Key"]))
        throw new InvalidOperationException("Falta configurar AdminApiKey:Key.");

    if (Environment.GetEnvironmentVariable("PORT") is { } portValue)
    {
        if (!int.TryParse(portValue, out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("PORT debe ser un entero entre 1 y 65535.");

        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");
    }
}

builder.Services.AddHealthChecks();
const int maxBodyBytes = 16 * 1024;
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = maxBodyBytes);
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<IApplicationService, ApplicationService>();
builder.Services.AddAuthentication(options => options.DefaultAuthenticateScheme = AdminApiKeyHandler.Policy)
    .AddScheme<AuthenticationSchemeOptions, AdminApiKeyHandler>(AdminApiKeyHandler.Policy, _ => { });
builder.Services.AddAuthorization(options => options.AddPolicy(AdminApiKeyHandler.Policy, policy =>
    policy.AddAuthenticationSchemes(AdminApiKeyHandler.Policy).RequireAuthenticatedUser()));
builder.Services.AddProblemDetails();
builder.Services.AddControllers().AddJsonOptions(options =>
    options.AllowInputFormatterExceptionMessages = false);

var proxies = builder.Configuration.GetSection("ReverseProxy:KnownProxies")
    .Get<string[]>()?.Select(IPAddress.Parse).ToArray() ?? [];
builder.Services.PostConfigure<ForwardedHeadersOptions>(options =>
{
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
    foreach (var proxy in proxies)
        options.KnownProxies.Add(proxy.IsIPv4MappedToIPv6 ? proxy.MapToIPv4() : proxy);

    // Una lista vacía nunca debe habilitar la confianza en cualquier remitente.
    options.ForwardedHeaders = proxies.Length == 0
        ? ForwardedHeaders.None
        : ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});

var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (builder.Environment.IsDevelopment())
{
    var local = builder.Configuration.GetSection("Cors:DevelopmentOrigins").Get<string[]>() ?? [];
    origins = [.. origins, .. local];
}
if (origins.Any(origin => origin.Contains('*')))
    throw new InvalidOperationException("CORS requiere orígenes explícitos.");
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
    policy.WithOrigins(origins).WithMethods("POST").WithHeaders("Content-Type")));

var limits = builder.Configuration.GetRequiredSection("RateLimiting");
var window = TimeSpan.FromSeconds(limits.GetValue<int>("WindowSeconds"));
var global = limits.GetValue<int>("Global");
var perIp = limits.GetValue<int>("PerIp");
if (global <= 0 || perIp <= 0 || window <= TimeSpan.Zero)
    throw new InvalidOperationException("Los límites y la ventana deben ser positivos.");

FixedWindowRateLimiterOptions WindowOptions(int permits) => new()
{
    PermitLimit = permits,
    Window = window,
    QueueLimit = 0
};

builder.Services.AddRateLimiter(options =>
{
    options.GlobalLimiter = PartitionedRateLimiter.CreateChained(
        PartitionedRateLimiter.Create<HttpContext, IPAddress>(context =>
        {
            // Las dos representaciones de una IPv4 comparten cuota sin depender de un hash.
            var ip = context.Connection.RemoteIpAddress ?? IPAddress.None;
            var key = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4() : ip;
            return RateLimitPartition.GetFixedWindowLimiter(key, _ => WindowOptions(perIp));
        }),
        PartitionedRateLimiter.Create<HttpContext, int>(_ =>
            RateLimitPartition.GetFixedWindowLimiter(0, _ => WindowOptions(global))));
    options.OnRejected = async (context, _) =>
        await Results.Problem(statusCode: 429, title: "Límite de solicitudes excedido.")
            .ExecuteAsync(context.HttpContext);
});

builder.Services.AddDbContext<EventTrackingDbContext>(options =>
{
    var connectionString = builder.Configuration.GetConnectionString("EventTracking");
    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException("Falta configurar ConnectionStrings:EventTracking.");
    }

    options.UseNpgsql(connectionString);
});

if (builder.Environment.IsDevelopment())
{
    builder.Services.AddSwaggerGen(options =>
    {
        options.IncludeXmlComments(typeof(Program).Assembly);
        options.AddSecurityDefinition(AdminApiKeyHandler.Policy, new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.ApiKey,
            In = ParameterLocation.Header,
            Name = AdminApiKeyHandler.Header,
            Description = "Clave administrativa para consultas y creación de aplicaciones. En producción usa HTTPS."
        });
        options.OperationFilter<AdminSecurityFilter>();
    });
}

var app = builder.Build();
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseRouting();
app.UseCors();
app.Use(async (context, next) =>
{
    try
    {
        if (context.Request.ContentLength > maxBodyBytes)
        {
            await Results.Problem(statusCode: 413).ExecuteAsync(context);
            return;
        }
        await next(context);
    }
    catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
    {
        // El cliente cerró la conexión.
    }
    catch (Exception error) when (!context.Response.HasStarted)
    {
        var problem = error switch
        {
            ValidationException validation => Results.Problem(statusCode: 400, detail: validation.Message),
            BadHttpRequestException badRequest => Results.Problem(statusCode: badRequest.StatusCode),
            _ => Results.Problem(statusCode: 500)
        };
        if (error is not (ValidationException or BadHttpRequestException))
            app.Logger.LogError("Error {ErrorType} en solicitud {TraceId}",
                error.GetType().Name, context.TraceIdentifier);
        await problem.ExecuteAsync(context);
    }
});
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false // Solo verifica el proceso, incluso si se agregan comprobaciones de BD.
}).DisableRateLimiting();
app.MapControllers();
await app.RunAsync();
