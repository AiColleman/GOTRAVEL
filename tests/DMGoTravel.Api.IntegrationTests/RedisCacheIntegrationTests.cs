using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Identity;
using DMGoTravel.Infrastructure.Integrations;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.Caching;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Redis;
using Xunit;

namespace DMGoTravel.Api.IntegrationTests;

[Collection("Integration")]
public sealed class RedisCacheIntegrationTests : ApiTestBase
{
    private const string AdminPassword = "Clave-ficticia-123";

    public RedisCacheIntegrationTests(ApiFactory factory) : base(factory)
    {
    }

    private static string RedisEndpoint =>
        Environment.GetEnvironmentVariable("Redis__ConnectionString") is { Length: > 0 } envRedis
            ? envRedis
            : "localhost:6379";

    [Fact(DisplayName = "US1 / ADR-019: Redis sirve lecturas públicas e invalida en O(1) por epoch entre múltiples réplicas")]
    public async Task Redis_ShouldServePublicReads_AndInvalidateAcrossMultipleReplicasOnAdminMutation()
    {
        var prefix = $"dmgo:it:{Guid.NewGuid():N}:";

        using var mux = await ConnectionMultiplexer.ConnectAsync($"{RedisEndpoint},abortConnect=false,connectTimeout=2000");
        mux.IsConnected.Should().BeTrue("el contenedor local de Redis debe estar accesible para la suite de integración 014");
        var redisDb = mux.GetDatabase();

        await using var replicaA = CreateRedisReplicaFactory(RedisEndpoint, prefix);
        await using var replicaB = CreateRedisReplicaFactory(RedisEndpoint, prefix);

        using var clientA = replicaA.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        using var clientB = replicaB.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        // 1. Primera lectura en réplica B -> MISS en Redis y población de entrada bajo epoch actual
        var firstRead = await clientB.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        firstRead.StatusCode.Should().Be(HttpStatusCode.OK);
        var firstJson = await ReadJsonAsync(firstRead);
        var firstItems = firstJson.GetProperty("items");
        firstItems.GetArrayLength().Should().BeGreaterThan(0);

        var tourId = firstItems[0].GetProperty("id").GetGuid();
        var initialPrice = firstItems[0].GetProperty("price").GetString()!;

        var server = mux.GetServers()[0];
        var cachedKeysBefore = server.Keys(pattern: $"{prefix}catalog:e*:*").ToArray();
        cachedKeysBefore.Should().NotBeEmpty("la primera consulta pública debe poblar la proyección DTO en Redis");

        // Segunda lectura en réplica A -> HIT compartido en Redis con idéntico contrato HTTP
        var secondRead = await clientA.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        secondRead.StatusCode.Should().Be(HttpStatusCode.OK);
        var secondJson = await ReadJsonAsync(secondRead);
        secondJson.GetProperty("items")[0].GetProperty("price").GetString().Should().Be(initialPrice);

        // 2. Administrador actualiza precio en réplica A -> incrementa epoch en Redis e invalida réplica B inmediatamente
        var adminToken = await CreateAdminTokenOnFactoryAsync(replicaA, clientA);
        var updatePriceReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/catalog/tours/{tourId}/pricing");
        updatePriceReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        updatePriceReq.Content = JsonContent.Create(new
        {
            normalPrice = "499.00",
            discountedPrice = "449.00"
        }, options: JsonOptions);

        var updateResp = await clientA.SendAsync(updatePriceReq, Ct);
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var epochVal = await redisDb.StringGetAsync($"{prefix}catalog:epoch");
        epochVal.HasValue.Should().BeTrue();
        ((long)epochVal).Should().BeGreaterThanOrEqualTo(1);

        // Réplica B observa el nuevo precio inmediatamente sin esperar expiración de TTL
        var readAfterMutation = await clientB.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        readAfterMutation.StatusCode.Should().Be(HttpStatusCode.OK);
        var updatedItems = (await ReadJsonAsync(readAfterMutation)).GetProperty("items");
        var updatedTour = updatedItems.EnumerateArray().Single(i => i.GetProperty("id").GetGuid() == tourId);
        updatedTour.GetProperty("price").GetString().Should().Be("449.00");

        // 3. Verificar también caché e invalidación en Redis para Hoteles (/api/v1/hotels) y Movilidad (/api/v1/mobility)
        (await clientB.GetAsync("/api/v1/hotels", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await clientB.GetAsync("/api/v1/mobility", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        server.Keys(pattern: $"{prefix}hotels:e*:*").Should().NotBeEmpty("la vitrina pública de hoteles debe cachearse en Redis");
        server.Keys(pattern: $"{prefix}mobility:e*:*").Should().NotBeEmpty("el listado público de movilidad debe cachearse en Redis");

        // Crear hotel y movilidad desde réplica A incrementa ambos epochs en Redis
        var createHotelReq = CreateBearerRequest(HttpMethod.Post, "/api/v1/admin/hotels", adminToken);
        createHotelReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        createHotelReq.Content = JsonContent.Create(new
        {
            name = "Hotel Redis Test",
            description = "Prueba invalidación hoteles",
            services = new[] { "Wifi" }
        }, options: JsonOptions);
        (await clientA.SendAsync(createHotelReq, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);

        var createMobReq = CreateBearerRequest(HttpMethod.Post, "/api/v1/admin/mobility", adminToken);
        createMobReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        createMobReq.Content = JsonContent.Create(new
        {
            name = "Van Redis Test",
            description = "Prueba invalidación movilidad",
            type = "van",
            capacity = 8
        }, options: JsonOptions);
        (await clientA.SendAsync(createMobReq, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);

        ((long)await redisDb.StringGetAsync($"{prefix}hotels:epoch")).Should().BeGreaterThanOrEqualTo(1);
        ((long)await redisDb.StringGetAsync($"{prefix}mobility:epoch")).Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact(DisplayName = "US1 / RP06: Detalle de salidas y reservas leen siempre de PostgreSQL y jamás cachean cupos ni reservas en Redis")]
    public async Task Redis_ShouldNeverCacheDepartureAvailabilityOrReservations()
    {
        var prefix = $"dmgo:it:rp06:{Guid.NewGuid():N}:";

        using var mux = await ConnectionMultiplexer.ConnectAsync($"{RedisEndpoint},abortConnect=false,connectTimeout=2000");
        var server = mux.GetServers()[0];

        await using var replica = CreateRedisReplicaFactory(RedisEndpoint, prefix);
        using var client = replica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var listResp = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        listResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var offerId = (await ReadJsonAsync(listResp)).GetProperty("items")[0].GetProperty("id").GetGuid();

        var detailBefore = await client.GetAsync($"/api/v1/catalog/tours/{offerId}", Ct);
        detailBefore.StatusCode.Should().Be(HttpStatusCode.OK);
        var detailBeforeJson = await ReadJsonAsync(detailBefore);
        var departureId = detailBeforeJson.GetProperty("departures")[0].GetProperty("id").GetGuid();
        var availableBefore = detailBeforeJson
            .GetProperty("departures")[0]
            .GetProperty("available")
            .GetInt32();

        var userToken = await RegisterVerifiedUserOnClientAsync(client);
        var resReq = CreateBearerRequest(HttpMethod.Post, "/api/v1/reservations", userToken);
        resReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        resReq.Content = JsonContent.Create(new { departureId, travelers = 2, lodging = (object?)null }, options: JsonOptions);
        var createReservation = await client.SendAsync(resReq, Ct);
        createReservation.StatusCode.Should().Be(HttpStatusCode.Created);

        // Detalle consulta directamente PostgreSQL y refleja los cupos descontados al instante
        var detailAfter = await client.GetAsync($"/api/v1/catalog/tours/{offerId}", Ct);
        detailAfter.StatusCode.Should().Be(HttpStatusCode.OK);
        var availableAfter = (await ReadJsonAsync(detailAfter))
            .GetProperty("departures")[0]
            .GetProperty("available")
            .GetInt32();

        availableAfter.Should().Be(availableBefore - 2);

        // Ninguna clave en Redis debe almacenar reservas, cupos, pagos ni secretos
        var allKeys = server.Keys(pattern: $"{prefix}*").Select(k => k.ToString()).ToArray();
        allKeys.Should().NotContain(k =>
            k.Contains("reservation", StringComparison.OrdinalIgnoreCase) ||
            k.Contains("departure", StringComparison.OrdinalIgnoreCase) ||
            k.Contains("inventory", StringComparison.OrdinalIgnoreCase) ||
            k.Contains("payment", StringComparison.OrdinalIgnoreCase));
    }

    [Fact(DisplayName = "US1 / AC02: Indisponibilidad total de Redis degrada en modo fail-open respondiendo 200 OK desde PostgreSQL")]
    public async Task Redis_WhenUnreachable_ShouldFailOpenWithoutHttp5xx()
    {
        var prefix = $"dmgo:it:failopen:{Guid.NewGuid():N}:";
        await using var deadRedisReplica = CreateRedisReplicaFactory("127.0.0.1:6399", prefix, timeoutMs: 80);
        using var client = deadRedisReplica.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var toursResp = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        toursResp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ReadJsonAsync(toursResp)).GetProperty("items").GetArrayLength().Should().BeGreaterThan(0);

        var mobilityResp = await client.GetAsync("/api/v1/mobility", Ct);
        mobilityResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var hotelsResp = await client.GetAsync("/api/v1/hotels", Ct);
        hotelsResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var healthResp = await client.GetAsync("/health", Ct);
        healthResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var healthJson = await ReadJsonAsync(healthResp);
        healthJson.GetProperty("status").GetString().Should().Be("Degraded");
        healthJson.GetProperty("dependencies").GetProperty("cache").GetProperty("status").GetString().Should().Be("Degraded");

        // Mutación administrativa tampoco falla aunque la invalidación en Redis no pueda conectarse
        var adminToken = await CreateAdminTokenOnFactoryAsync(deadRedisReplica, client);
        var tourId = (await ReadJsonAsync(await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct)))
            .GetProperty("items")[0].GetProperty("id").GetGuid();
        var updatePriceReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/catalog/tours/{tourId}/pricing");
        updatePriceReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        updatePriceReq.Content = JsonContent.Create(new
        {
            normalPrice = "310.00",
            discountedPrice = (string?)null
        }, options: JsonOptions);

        var updateResp = await client.SendAsync(updatePriceReq, Ct);
        updateResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private WebApplicationFactory<Program> CreateRedisReplicaFactory(
        string redisConnectionString,
        string instancePrefix,
        int timeoutMs = 200)
    {
        return Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<ExternalProviderOptions>(options =>
                {
                    options.ResendApiKey = "";
                    options.CulqiSecretKey = "";
                });
                services.PostConfigure<RedisCacheOptions>(options =>
                {
                    options.Provider = "Redis";
                    options.Enabled = true;
                    options.TtlSeconds = 30;
                    options.ConnectionString = redisConnectionString;
                    options.InstancePrefix = instancePrefix;
                    options.OperationTimeoutMs = timeoutMs;
                });
            });
        });
    }

    private static async Task<string> RegisterVerifiedUserOnClientAsync(HttpClient client)
    {
        var email = $"it-redis-{Guid.NewGuid():N}@example.test";
        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = AdminPassword, fullName = "Cliente Redis Test", phone = (string?)null },
            JsonOptions,
            Ct);
        var bodyText = await register.Content.ReadAsStringAsync(Ct);
        register.StatusCode.Should().Be(HttpStatusCode.Created, bodyText);

        var tokenResp = await client.GetAsync($"/api/v1/auth/dev/verification-token?email={Uri.EscapeDataString(email)}", Ct);
        tokenResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyToken = (await ReadJsonAsync(tokenResp)).GetProperty("token").GetString()!;

        var verifyResp = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token = verifyToken }, JsonOptions, Ct);
        verifyResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = AdminPassword }, JsonOptions, Ct);
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ReadJsonAsync(loginResp)).GetProperty("accessToken").GetString()!;
    }

    private static async Task<string> CreateAdminTokenOnFactoryAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client)
    {
        var email = $"admin-redis-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Users.Add(User.CreateAdmin(email, hasher.Hash(AdminPassword), "Admin Redis Test"));
            await db.SaveChangesAsync(Ct);
        }

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = AdminPassword },
            JsonOptions,
            Ct);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        return json.GetProperty("accessToken").GetString()!;
    }
}
