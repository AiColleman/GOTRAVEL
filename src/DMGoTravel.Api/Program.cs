using DMGoTravel.Api.Auth;
using DMGoTravel.Api.Endpoints;
using DMGoTravel.Api.Middlewares;
using DMGoTravel.Application;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Infrastructure;
using DMGoTravel.Infrastructure.Auth;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.DataProtection;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);
if (builder.Environment.IsDevelopment())
{
    LoadDevelopmentDotEnv(builder.Configuration, builder.Environment.ContentRootPath);
}
builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

// Soporte nativo para la variable PORT inyectada por contenedores cloud (en AWS EC2 se usa ASPNETCORE_HTTP_PORTS=8080)
var cloudPort = Environment.GetEnvironmentVariable("PORT");
if (!string.IsNullOrWhiteSpace(cloudPort) &&
    string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("ASPNETCORE_URLS")))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{cloudPort}");
}

// Reconocer cabeceras X-Forwarded-For y X-Forwarded-Proto detrás de CloudFront + ALB (2 saltos de proxy, ADR-020)
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 2;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// En este entorno Windows el proveedor EventLog puede fallar por permisos.
// La API usa consola para que un fallo de infraestructura no derribe el proceso.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

// Data Protection: en Development las claves se guardan en App_Data (fuera de Git);
// fuera de Development se persisten en PostgreSQL para mantener el contenedor Docker stateless (AWS EC2).
var dataProtectionBuilder = builder.Services.AddDataProtection()
    .SetApplicationName("DMGoTravel");

if (builder.Environment.IsDevelopment())
{
    var dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys");
    Directory.CreateDirectory(dataProtectionKeysPath);
    dataProtectionBuilder.PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
}
else
{
    builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
        new ConfigureOptions<KeyManagementOptions>(options =>
            options.XmlRepository = new EfCoreDataProtectionXmlRepository(
                sp.GetRequiredService<IServiceScopeFactory>())));
}

// Fuera de Development los secretos de webhooks son obligatorios: sin ellos se usarían
// valores de desarrollo conocidos y cualquiera podría falsificar eventos de Culqi o Resend.
if (!builder.Environment.IsDevelopment())
{
    EnsureProductionSecret(builder.Configuration, "Culqi:WebhookSecret");
    EnsureProductionSecret(builder.Configuration, "Resend:WebhookSecret");
    EnsureProductionConnectionSafety(builder.Configuration);
}

// Registro de capas de Clean Architecture
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ICorrelationContext, HttpCorrelationContext>();

builder.Services.Configure<FormOptions>(options =>
{
    options.MemoryBufferThreshold = 10_485_760; // 10 MB buffer en memoria para uploads sin I/O a disco temp
    options.MultipartBodyLengthLimit = 10_485_760; // 10 MB límite para permitir validación de 413 a nivel de aplicación
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<JwtKeyProvider>((options, keys) =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = keys.CreateValidationParameters();

        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                context.Response.Headers.WWWAuthenticate = "Bearer";
                await WriteProblemAsync(
                    context.HttpContext,
                    StatusCodes.Status401Unauthorized,
                    "unauthenticated",
                    "No autenticado",
                    "Se requiere autenticación para acceder a este recurso.");
            },
            OnForbidden = async context =>
            {
                await WriteProblemAsync(
                    context.HttpContext,
                    StatusCodes.Status403Forbidden,
                    "forbidden",
                    "Prohibido",
                    "No tiene permisos para realizar esta operación.");
            }
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    var configuredOrigins = builder.Configuration
        .GetSection("Cors:AllowedOrigins")
        .Get<string[]>();

    var allowedOrigins = configuredOrigins is { Length: > 0 }
        ? configuredOrigins
        :
        [
            "http://localhost:5173",
            "https://localhost:5173",
            "http://localhost:5174",
            "https://localhost:5174"
        ];

    options.AddPolicy("spa", policy =>
    {
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()
            .WithExposedHeaders("ETag", "X-Correlation-Id", "X-Report-Reference-At", "X-Export-Reference-At", "Content-Disposition", "Retry-After", "X-RateLimit-Limit", "X-RateLimit-Remaining", "X-Voucher-Signature");
    });
});

var app = builder.Build();

// Debe ir primero para que Scheme/Host/IsHttps reflejen HTTPS detrás de CloudFront + ALB
app.UseForwardedHeaders();

// Middleware de tratamiento global de errores RFC 7807 (DEC-220)
app.UseMiddleware<ProblemDetailsMiddleware>();

// Cabeceras defensivas HTTP (AC04 / OWASP ZAP CWE-693)
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        context.Response.Headers.TryAdd("X-Content-Type-Options", "nosniff");
        var isPublicMedia = context.Request.Path.StartsWithSegments("/api/v1/media", StringComparison.OrdinalIgnoreCase);
        context.Response.Headers.TryAdd("Cross-Origin-Resource-Policy", isPublicMedia ? "cross-origin" : "same-origin");
        return Task.CompletedTask;
    });
    await next();
});

app.UseCors("spa");
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}
app.UseAuthentication();
app.UseMiddleware<RateLimitingMiddleware>();
app.UseAuthorization();

// Endpoint de diagnóstico de salud (FR-014: retrocompatible + estado de dependencias)
app.MapGet("/health", async (IInfrastructureHealthProbe healthProbe, CancellationToken ct) =>
{
    var snapshot = await healthProbe.ProbeAsync(ct);
    var body = new
    {
        status = snapshot.OverallStatus,
        service = "DMGoTravel.Api",
        version = "0.1.0-alpha",
        timestamp = DateTime.UtcNow,
        dependencies = new
        {
            postgres = new { status = snapshot.Dependencies.Postgres.Status },
            cache = new { provider = snapshot.Dependencies.Cache.Provider, status = snapshot.Dependencies.Cache.Status },
            messaging = new { provider = snapshot.Dependencies.Messaging.Provider, status = snapshot.Dependencies.Messaging.Status }
        }
    };

    return snapshot.IsPostgresHealthy
        ? Results.Ok(body)
        : Results.Json(body, statusCode: StatusCodes.Status503ServiceUnavailable);
});

app.MapAuthEndpoints();
app.MapCatalogEndpoints();
app.MapAdminCatalogEndpoints();
app.MapHotelEndpoints();
app.MapMobilityEndpoints();
app.MapReservationEndpoints();
app.MapPaymentEndpoints();
app.MapProfileEndpoints();
app.MapAdminReservationEndpoints();
app.MapAdminClientEndpoints();
app.MapAuditEndpoints();
app.MapAdminExportEndpoints();
app.MapAdminReportEndpoints();
app.MapWebhookEndpoints();
app.MapAdminRefundEndpoints();
app.MapAdminNotificationEndpoints();
app.MapAdminInfrastructureEndpoints();
app.MapMediaEndpoints();
app.MapOpenApiEndpoints();

if (app.Environment.IsDevelopment())
{
    // Herramienta local para obtener el token de verificación sin enviar correo real.
    app.MapGet("/api/v1/auth/dev/verification-token", (string email, IDevEmailTokenStore store) =>
    {
        if (store.TryGet(email, out var token) && token is not null)
        {
            return Results.Ok(new { token });
        }

        return Results.NotFound();
    })
    .AllowAnonymous()
    .WithTags("Dev");

    // Herramienta local para obtener el token de restablecimiento sin enviar correo real.
    app.MapGet("/api/v1/auth/dev/password-reset-token", (string email, IDevEmailTokenStore store) =>
    {
        if (store.TryGetPasswordReset(email, out var token) && token is not null)
        {
            return Results.Ok(new { token });
        }

        return Results.NotFound();
    })
    .AllowAnonymous()
    .WithTags("Dev");

    // Herramienta local para obtener el token de cambio de correo sin enviar correo real.
    app.MapGet("/api/v1/profile/dev/email-change-token", (string email, IDevEmailTokenStore store) =>
    {
        if (store.TryGetEmailChange(email, out var token) && token is not null)
        {
            return Results.Ok(new { token });
        }

        return Results.NotFound();
    })
    .AllowAnonymous()
    .WithTags("Dev");
}

var shouldAutoMigrate = app.Environment.IsDevelopment() ||
                        app.Configuration.GetValue("Database:AutoMigrateOnStartup", false);

if (shouldAutoMigrate)
{
    using var scope = app.Services.CreateScope();
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();
        if (app.Environment.IsDevelopment())
        {
            await DevelopmentDataSeeder.SeedAsync(scope.ServiceProvider);
        }
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(
            ex,
            "No se pudieron aplicar migraciones o sembrar datos iniciales. Verifique PostgreSQL.");
    }
}

if (!app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    try
    {
        await AdminBootstrapper.EnsureAdminAsync(scope.ServiceProvider, app.Configuration, app.Logger);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "No se pudo crear la cuenta administrativa inicial (AdminBootstrap).");
    }

    try
    {
        await DevelopmentDataSeeder.SeedOfficialHotelsCatalogAsync(
            scope.ServiceProvider,
            useStaticFrontendAssets: true);
    }
    catch (Exception ex)
    {
        app.Logger.LogError(ex, "No se pudo sembrar el catálogo oficial de hoteles aliados en producción.");
    }
}

static void LoadDevelopmentDotEnv(ConfigurationManager configuration, string contentRootPath)
{
    var candidates = new[]
    {
        Path.Combine(contentRootPath, ".env"),
        Path.GetFullPath(Path.Combine(contentRootPath, "..", "..", ".env"))
    };

    var envFile = candidates.FirstOrDefault(File.Exists);
    if (envFile is null)
    {
        return;
    }

    var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    foreach (var rawLine in File.ReadAllLines(envFile))
    {
        var line = rawLine.Trim();
        if (line.Length == 0 || line.StartsWith('#'))
        {
            continue;
        }

        var eqIdx = line.IndexOf('=');
        if (eqIdx <= 0)
        {
            continue;
        }

        var rawKey = line[..eqIdx].Trim();
        if (!rawKey.Contains("__", StringComparison.Ordinal))
        {
            continue;
        }

        // Las variables de entorno reales del proceso siempre tienen prioridad sobre .env
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(rawKey)))
        {
            continue;
        }

        var configKey = rawKey.Replace("__", ":", StringComparison.Ordinal);
        var val = line[(eqIdx + 1)..].Trim().Trim('"', '\'');
        if (val.Contains("sample", StringComparison.OrdinalIgnoreCase) ||
            val.StartsWith("your-", StringComparison.OrdinalIgnoreCase))
        {
            continue;
        }

        values[configKey] = val;
    }

    if (values.Count > 0)
    {
        configuration.AddInMemoryCollection(values);
    }
}

static void EnsureProductionSecret(IConfiguration configuration, string key)
{
    var value = configuration[key];
    if (string.IsNullOrWhiteSpace(value) ||
        value.StartsWith("whsec_dev_", StringComparison.OrdinalIgnoreCase) ||
        value.Contains("sample", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            $"{key} es obligatorio fuera de Development (variable de entorno {key.Replace(":", "__")}).");
    }
}

static void EnsureProductionConnectionSafety(IConfiguration configuration)
{
    var dbConn = configuration.GetConnectionString("DefaultConnection") ?? string.Empty;
    if (dbConn.Contains("dmgotravel_aws_password_2026", StringComparison.OrdinalIgnoreCase) ||
        dbConn.Contains("dmgotravel_password_2026", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "ConnectionStrings:DefaultConnection no puede usar credenciales locales de desarrollo fuera de Development.");
    }

    var rabbitConn = configuration["RabbitMq:ConnectionString"] ?? string.Empty;
    if (rabbitConn.Contains("dmgotravel_aws_rabbit_2026", StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "RabbitMq:ConnectionString no puede usar credenciales locales de desarrollo fuera de Development.");
    }
}

static Task WriteProblemAsync(HttpContext context, int status, string code, string title, string detail)
{
    context.Response.StatusCode = status;
    context.Response.ContentType = "application/problem+json";

    var problem = new
    {
        type = $"https://dmgotravel.com/errors/{code}",
        title,
        status,
        code,
        traceId = Activity.Current?.Id ?? context.TraceIdentifier,
        detail,
        instance = context.Request.Path.Value
    };

    var json = JsonSerializer.Serialize(problem, new JsonSerializerOptions
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    });

    return context.Response.WriteAsync(json);
}

app.Run();

/// <summary>
/// Punto de entrada expuesto para las pruebas de integración con WebApplicationFactory.
/// </summary>
public partial class Program { }
