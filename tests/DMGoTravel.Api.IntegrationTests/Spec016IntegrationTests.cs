using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Identity;
using DMGoTravel.Domain.Modules.Notifications;
using DMGoTravel.Infrastructure.Integrations;
using DMGoTravel.Infrastructure.Messaging;
using DMGoTravel.Infrastructure.Persistence;
using DMGoTravel.Infrastructure.Persistence.Caching;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RabbitMQ.Client;
using Xunit;

namespace DMGoTravel.Api.IntegrationTests;

[Collection("Integration")]
public sealed class Spec016IntegrationTests : ApiTestBase
{
    private const string TestPassword = "Clave-ficticia-123";

    public Spec016IntegrationTests(ApiFactory factory) : base(factory)
    {
    }

    private static string RabbitMqUri =>
        Environment.GetEnvironmentVariable("RabbitMq__ConnectionString") is { Length: > 0 } envUri
            ? envUri
            : "amqp://dmgotravel_aws_rabbit:dmgotravel_aws_rabbit_2026@127.0.0.1:5672/";

    private static string RedisEndpoint =>
        Environment.GetEnvironmentVariable("Redis__ConnectionString") is { Length: > 0 } envRedis
            ? envRedis
            : "127.0.0.1:6379";

    [Fact(DisplayName = "Spec 016 US1: Consola Admin expone observabilidad viva, purga caché en O(1) y ejecuta replay desde DLQ con auditoría")]
    public async Task AdminInfrastructure_ShouldExposeOverview_PurgeCache_AndReplayDlqWithAudit()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var prefix = $"dmgo:it016:{runId}:";
        var spyEmail = new SpyEmailSender();

        await using var host = CreateFullDistributedFactory(runId, prefix, spyEmail);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        // 1. Cliente no-admin recibe 403 Forbidden
        var travelerToken = await RegisterVerifiedUserAsync(client);
        using (var forbiddenReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/infrastructure/overview"))
        {
            forbiddenReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", travelerToken);
            var forbiddenResp = await client.SendAsync(forbiddenReq, Ct);
            forbiddenResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        }

        // 2. Calentar caché pública (1 miss + 1 hit)
        (await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        var adminToken = await CreateAdminTokenAsync(host, client);

        using var overviewReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/infrastructure/overview");
        overviewReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var overviewResp = await client.SendAsync(overviewReq, Ct);
        overviewResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var overviewJson = await ReadJsonAsync(overviewResp);
        overviewJson.GetProperty("overallStatus").GetString().Should().Be("Healthy");
        overviewJson.GetProperty("dependencies").GetProperty("postgres").GetProperty("status").GetString().Should().Be("Healthy");
        overviewJson.GetProperty("dependencies").GetProperty("cache").GetProperty("provider").GetString().Should().Be("Redis");
        overviewJson.GetProperty("dependencies").GetProperty("messaging").GetProperty("provider").GetString().Should().Be("RabbitMq");
        overviewJson.GetProperty("cache").GetProperty("hits").GetInt64().Should().BeGreaterThanOrEqualTo(1);
        overviewJson.GetProperty("queues").GetArrayLength().Should().Be(5);

        // 3. Purga O(1) de caché incrementa epochs y persiste AuditLog
        using var purgeReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/infrastructure/cache/purge")
        {
            Content = JsonContent.Create(new { scope = "catalog" }, options: JsonOptions)
        };
        purgeReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var purgeResp = await client.SendAsync(purgeReq, Ct);
        purgeResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var purgeJson = await ReadJsonAsync(purgeResp);
        purgeJson.GetProperty("epochs").GetProperty("catalog").GetInt64().Should().BeGreaterThanOrEqualTo(1);

        // 4. Sembrar un mensaje válido en la DLQ de notificaciones y ejecutar Replay DLQ
        Guid dlqDeliveryId;
        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var pending = NotificationDelivery.Create(
                "reservation.confirmed",
                "dlq-replay@dmgotravel.test",
                "Prueba replay DLQ",
                "Contenido de prueba para replay DLQ",
                DateTime.UtcNow,
                $"corr-dlq-{runId}");
            // Marcar QueuedAtUtc para que OutboxRelayWorker no lo tome por su cuenta; llegará solo vía DLQ Replay
            db.NotificationDeliveries.Add(pending);
            db.Entry(pending).Property<DateTime?>("QueuedAtUtc").CurrentValue = DateTime.UtcNow;
            await db.SaveChangesAsync(Ct);
            dlqDeliveryId = pending.PublicId;
        }

        var dlqName = $"it.{runId}.dmgo.notifications.dispatch.dlq";
        var dlxName = $"dmgo.dlx.{runId}";
        var dlqRoutingKey = $"it.{runId}.dmgo.notifications.dispatch.dlq";
        var envelopeJson = JsonSerializer.Serialize(new MessageEnvelope<NotificationDispatchPayload>(
            MessageId: Guid.NewGuid(),
            EventType: RabbitMqTopology.NotificationEventType,
            SchemaVersion: 1,
            CorrelationId: $"corr-dlq-{runId}",
            OccurredAtUtc: DateTime.UtcNow,
            Attempt: 5,
            Payload: new NotificationDispatchPayload(dlqDeliveryId)), JsonOptions);

        await PublishRawToExchangeAsync(dlxName, dlqRoutingKey, envelopeJson);

        await WaitUntilAsync(async () => await GetQueueMessageCountAsync(dlqName) >= 1, timeoutMs: 3000);

        using var replayReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/infrastructure/queues/notifications/replay-dlq")
        {
            Content = JsonContent.Create(new { maxMessages = 10 }, options: JsonOptions)
        };
        replayReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var replayResp = await client.SendAsync(replayReq, Ct);
        replayResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var replayJson = await ReadJsonAsync(replayResp);
        replayJson.GetProperty("replayedCount").GetInt32().Should().Be(1);

        await WaitUntilAsync(async () =>
        {
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.NotificationDeliveries.AsNoTracking()
                .SingleAsync(d => d.PublicId == dlqDeliveryId, Ct);
            return row.Status == NotificationDelivery.StatusSent;
        }, timeoutMs: 10000);

        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var purgeAudited = await db.AuditLogs.AsNoTracking()
                .AnyAsync(a => a.Action == AuditActions.AdminInfrastructureCachePurge, Ct);
            var replayAudited = await db.AuditLogs.AsNoTracking()
                .AnyAsync(a => a.Action == AuditActions.AdminInfrastructureDlqReplay, Ct);
            purgeAudited.Should().BeTrue();
            replayAudited.Should().BeTrue();
        }
    }

    [Fact(DisplayName = "Spec 016 US2: Rate Limiting distribuido responde 429 RFC 7807 con Retry-After, degrada fail-open y Trending ZSET ordena popularidad")]
    public async Task RateLimitingAndTrending_ShouldEnforce429_FailOpenWhenRedisDown_AndTrackZSetRanking()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var prefix = $"dmgo:it016:{runId}:";

        await using var host = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<RedisCacheOptions>(opts =>
                {
                    opts.Provider = "Redis";
                    opts.ConnectionString = RedisEndpoint;
                    opts.InstancePrefix = prefix;
                    opts.OperationTimeoutMs = 300;
                });
                services.PostConfigure<RateLimitingOptions>(opts =>
                {
                    opts.Enabled = true;
                    opts.WindowSeconds = 60;
                    opts.LoginPermitLimit = 2;
                    opts.RegisterPermitLimit = 20;
                });
            });
        });

        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        // 1. Trending ZSET: consultar un tour 2 veces incrementa su puntaje en Redis ZSET
        var listResp = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        var tourId = (await ReadJsonAsync(listResp)).GetProperty("items")[0].GetProperty("id").GetGuid();

        (await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        var trendingResp = await client.GetAsync("/api/v1/catalog/trending?limit=5", Ct);
        trendingResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var trendingJson = await ReadJsonAsync(trendingResp);
        var topOffers = trendingJson.GetProperty("offers");
        topOffers.GetArrayLength().Should().BeGreaterThanOrEqualTo(1);
        topOffers[0].GetProperty("id").GetGuid().Should().Be(tourId);
        topOffers[0].GetProperty("score").GetDouble().Should().BeGreaterThanOrEqualTo(2.0);
        topOffers[0].GetProperty("rank").GetInt32().Should().Be(1);

        // 2. Rate Limiting: límite de 2 intentos en /api/v1/auth/login -> 3er intento recibe 429 + Retry-After + ProblemDetails
        for (var i = 0; i < 2; i++)
        {
            var attempt = await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new { email = "nadie@dmgotravel.test", password = "WrongPassword123!" },
                JsonOptions,
                Ct);
            attempt.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }

        var throttled = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email = "nadie@dmgotravel.test", password = "WrongPassword123!" },
            JsonOptions,
            Ct);

        throttled.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        throttled.Headers.Contains("Retry-After").Should().BeTrue();
        var problem = await ReadJsonAsync(throttled);
        problem.GetProperty("code").GetString().Should().Be("rate_limit_exceeded");
        problem.GetProperty("status").GetInt32().Should().Be(429);

        // 3. Fail-open (RP06): si Redis apunta a un puerto cerrado, no lanza 500 Internal Server Error
        await using var brokenRedisHost = Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.PostConfigure<RedisCacheOptions>(opts =>
                {
                    opts.Provider = "Redis";
                    opts.ConnectionString = "127.0.0.1:6399";
                    opts.InstancePrefix = prefix;
                    opts.OperationTimeoutMs = 80;
                });
                services.PostConfigure<RateLimitingOptions>(opts =>
                {
                    opts.Enabled = true;
                    opts.LoginPermitLimit = 5;
                });
            });
        });

        using var brokenClient = brokenRedisHost.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var failOpenTrending = await brokenClient.GetAsync("/api/v1/catalog/trending", Ct);
        failOpenTrending.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact(DisplayName = "Spec 016 US3: Confirmación de pago pre-genera Voucher QR HMAC-SHA256 vía RabbitMQ, emite PDF 1.4 vectorial y valida firma")]
    public async Task VoucherPipeline_ShouldPrewarmSignedQrViaRabbitMq_ServePdf14_AndRejectTamperedSignature()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var prefix = $"dmgo:it016:{runId}:";
        var spyEmail = new SpyEmailSender();

        await using var host = CreateFullDistributedFactory(runId, prefix, spyEmail);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var ownerToken = await RegisterVerifiedUserAsync(client);
        var strangerToken = await RegisterVerifiedUserAsync(client);

        // Obtener salida activa del tour sembrado
        var toursResp = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        var tourId = (await ReadJsonAsync(toursResp)).GetProperty("items")[0].GetProperty("id").GetGuid();
        var detailResp = await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct);
        var departureId = (await ReadJsonAsync(detailResp)).GetProperty("departures")[0].GetProperty("id").GetGuid();

        // Crear reserva pendiente
        using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reservations")
        {
            Content = JsonContent.Create(new { departureId, travelers = 2 }, options: JsonOptions)
        };
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        createReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        var createResp = await client.SendAsync(createReq, Ct);
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservationId = (await ReadJsonAsync(createResp)).GetProperty("id").GetGuid();

        // Antes del pago (Pending) -> el voucher devuelve 409 Conflict
        using (var pendingVoucherReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/reservations/{reservationId}/voucher.pdf"))
        {
            pendingVoucherReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
            var pendingVoucherResp = await client.SendAsync(pendingVoucherReq, Ct);
            pendingVoucherResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }

        // Confirmar pago -> dispara dmgo.documents.voucher en RabbitMQ
        using var payReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/reservations/{reservationId}/payments")
        {
            Content = JsonContent.Create(new { method = "card", tokenId = "tkn_test_spec016" }, options: JsonOptions)
        };
        payReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        payReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        var payResp = await client.SendAsync(payReq, Ct);
        payResp.StatusCode.Should().Be(HttpStatusCode.Created);

        // Esperar a que RabbitMqVoucherConsumer pre-caliente el voucher firmado en Redis
        string verificationCode = string.Empty;
        await WaitUntilAsync(async () =>
        {
            using var vReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/reservations/{reservationId}/voucher");
            vReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
            var vResp = await client.SendAsync(vReq, Ct);
            if (vResp.StatusCode != HttpStatusCode.OK)
            {
                return false;
            }

            var vJson = await ReadJsonAsync(vResp);
            verificationCode = vJson.GetProperty("verificationCode").GetString() ?? string.Empty;
            return vJson.GetProperty("prewarmedByWorker").GetBoolean();
        }, timeoutMs: 10000);

        verificationCode.Should().StartWith("DMGO-V1.");

        // Usuario ajeno recibe 404 Not Found (Principio V / RS05)
        using (var strangerReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/reservations/{reservationId}/voucher.pdf"))
        {
            strangerReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", strangerToken);
            var strangerResp = await client.SendAsync(strangerReq, Ct);
            strangerResp.StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        // Descargar PDF 1.4 oficial con QR vectorial incrustado
        using var pdfReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/reservations/{reservationId}/voucher.pdf");
        pdfReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ownerToken);
        var pdfResp = await client.SendAsync(pdfReq, Ct);
        pdfResp.StatusCode.Should().Be(HttpStatusCode.OK);
        pdfResp.Content.Headers.ContentType?.MediaType.Should().Be("application/pdf");
        pdfResp.Headers.Contains("X-Voucher-Signature").Should().BeTrue();

        var pdfBytes = await pdfResp.Content.ReadAsByteArrayAsync(Ct);
        var pdfAscii = Encoding.ASCII.GetString(pdfBytes);
        pdfAscii.Should().StartWith("%PDF-1.4\n");
        pdfAscii.Should().Contain("CONTROL DE EMBARQUE CON FIRMA CRIPTOGRAFICA QR");
        pdfAscii.Should().Contain("re f\n");
        pdfAscii.TrimEnd().Should().EndWith("%%EOF");

        // Verificar autenticidad HMAC-SHA256 en /api/v1/vouchers/verify
        var verifyOkResp = await client.GetAsync($"/api/v1/vouchers/verify?code={Uri.EscapeDataString(verificationCode)}", Ct);
        verifyOkResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyOkJson = await ReadJsonAsync(verifyOkResp);
        verifyOkJson.GetProperty("valid").GetBoolean().Should().BeTrue();
        verifyOkJson.GetProperty("status").GetString().Should().Be("confirmed");
        verifyOkJson.GetProperty("maskedTraveler").GetString().Should().Contain("***");

        // Alterar 1 carácter hexadecimal de la firma HMAC -> rechazo inmediato
        var lastChar = verificationCode[^1] == 'A' ? 'B' : 'A';
        var tamperedCode = verificationCode[..^1] + lastChar;
        var verifyBadResp = await client.GetAsync($"/api/v1/vouchers/verify?code={Uri.EscapeDataString(tamperedCode)}", Ct);
        verifyBadResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyBadJson = await ReadJsonAsync(verifyBadResp);
        verifyBadJson.GetProperty("valid").GetBoolean().Should().BeFalse();
        verifyBadJson.GetProperty("reason").GetString().Should().Be("invalid_signature");
    }

    [Fact(DisplayName = "Spec 016 US3: Cola diferida TTL en RabbitMQ envía 1 recordatorio pre-expiración si la reserva sigue pendiente")]
    public async Task ReminderDelayedQueue_ShouldSendSinglePaymentReminderWhenReservationRemainsPending()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var prefix = $"dmgo:it016:{runId}:";
        var spyEmail = new SpyEmailSender();

        await using var host = CreateFullDistributedFactory(runId, prefix, spyEmail, reminderDelayTtlMs: 250);
        using var client = host.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var travelerToken = await RegisterVerifiedUserAsync(client);

        var toursResp = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        var tourId = (await ReadJsonAsync(toursResp)).GetProperty("items")[0].GetProperty("id").GetGuid();
        var detailResp = await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct);
        var departureId = (await ReadJsonAsync(detailResp)).GetProperty("departures")[0].GetProperty("id").GetGuid();

        using var createReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/reservations")
        {
            Content = JsonContent.Create(new { departureId, travelers = 1 }, options: JsonOptions)
        };
        createReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", travelerToken);
        createReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("D"));
        var createResp = await client.SendAsync(createReq, Ct);
        createResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservationNumber = (await ReadJsonAsync(createResp)).GetProperty("reservationNumber").GetString()!;

        // Esperar a que dmgo.reservations.reminder.delay (TTL 250ms) haga dead-letter a dmgo.reservations.reminder
        // y genere exactamente 1 NotificationDelivery con template "reservation.payment_reminder"
        await WaitUntilAsync(async () =>
        {
            using var scope = host.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await db.NotificationDeliveries.AsNoTracking()
                .AnyAsync(d => d.Template == "reservation.payment_reminder" && d.Subject.Contains(reservationNumber), Ct);
        }, timeoutMs: 10000);

        using (var scope = host.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var count = await db.NotificationDeliveries.AsNoTracking()
                .CountAsync(d => d.Template == "reservation.payment_reminder" && d.Subject.Contains(reservationNumber), Ct);
            count.Should().Be(1);
        }
    }

    private WebApplicationFactory<Program> CreateFullDistributedFactory(
        string runId,
        string redisPrefix,
        SpyEmailSender spyEmail,
        int reminderDelayTtlMs = 60_000)
    {
        return Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton<IEmailSender>(spyEmail);

                services.PostConfigure<ExternalProviderOptions>(opts =>
                {
                    opts.ResendApiKey = "";
                    opts.CulqiSecretKey = "";
                });

                services.PostConfigure<RedisCacheOptions>(opts =>
                {
                    opts.Provider = "Redis";
                    opts.Enabled = true;
                    opts.TtlSeconds = 30;
                    opts.ConnectionString = RedisEndpoint;
                    opts.InstancePrefix = redisPrefix;
                    opts.OperationTimeoutMs = 300;
                });

                services.PostConfigure<MessagingOptions>(opts =>
                {
                    opts.Provider = "RabbitMq";
                    opts.OutboxRelayPollSeconds = 1;
                    opts.ConnectionString = RabbitMqUri;
                    opts.ExchangeName = $"dmgo.events.{runId}";
                    opts.RetryExchangeName = $"dmgo.retry.{runId}";
                    opts.DeadLetterExchangeName = $"dmgo.dlx.{runId}";
                    opts.QueuePrefix = $"it.{runId}.";
                    opts.PrefetchCount = 5;
                    opts.MaxRetries = 3;
                    opts.NotificationRetryTtlMs = 200;
                    opts.VoucherRetryTtlMs = 200;
                    opts.ReminderRetryTtlMs = 200;
                    opts.ReminderDelayTtlMs = reminderDelayTtlMs;
                });
            });
        });
    }

    private static async Task<string> RegisterVerifiedUserAsync(HttpClient client)
    {
        var email = $"it016-{Guid.NewGuid():N}@example.test";
        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = TestPassword, fullName = "Viajero Spec 016", phone = (string?)null },
            JsonOptions,
            Ct);
        register.StatusCode.Should().Be(HttpStatusCode.Created);

        var tokenResp = await client.GetAsync($"/api/v1/auth/dev/verification-token?email={Uri.EscapeDataString(email)}", Ct);
        tokenResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var verifyToken = (await ReadJsonAsync(tokenResp)).GetProperty("token").GetString()!;

        var verifyResp = await client.PostAsJsonAsync("/api/v1/auth/verify-email", new { token = verifyToken }, JsonOptions, Ct);
        verifyResp.StatusCode.Should().Be(HttpStatusCode.OK);

        var loginResp = await client.PostAsJsonAsync("/api/v1/auth/login", new { email, password = TestPassword }, JsonOptions, Ct);
        loginResp.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ReadJsonAsync(loginResp)).GetProperty("accessToken").GetString()!;
    }

    private static async Task<string> CreateAdminTokenAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client)
    {
        var email = $"admin016-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Users.Add(User.CreateAdmin(email, hasher.Hash(TestPassword), "Admin Spec 016"));
            await db.SaveChangesAsync(Ct);
        }

        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new { email, password = TestPassword },
            JsonOptions,
            Ct);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await ReadJsonAsync(login)).GetProperty("accessToken").GetString()!;
    }

    private static async Task PublishRawToExchangeAsync(string exchange, string routingKey, string rawBody)
    {
        var factory = new ConnectionFactory { Uri = new Uri(RabbitMqUri) };
        await using var conn = await factory.CreateConnectionAsync(Ct);
        await using var ch = await conn.CreateChannelAsync(cancellationToken: Ct);
        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };
        await ch.BasicPublishAsync(
            exchange: exchange,
            routingKey: routingKey,
            mandatory: true,
            basicProperties: props,
            body: Encoding.UTF8.GetBytes(rawBody),
            cancellationToken: Ct);
    }

    private static async Task<uint> GetQueueMessageCountAsync(string queueName)
    {
        var factory = new ConnectionFactory { Uri = new Uri(RabbitMqUri) };
        await using var conn = await factory.CreateConnectionAsync(Ct);
        await using var ch = await conn.CreateChannelAsync(cancellationToken: Ct);
        var ok = await ch.QueueDeclarePassiveAsync(queueName, Ct);
        return ok.MessageCount;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> predicate, int timeoutMs)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (await predicate())
            {
                return;
            }

            await Task.Delay(150, Ct);
        }

        (await predicate()).Should().BeTrue($"la condición asíncrona no se cumplió dentro de {timeoutMs} ms");
    }

    private sealed class SpyEmailSender : IEmailSender
    {
        private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

        public Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default)
        {
            _counts.AddOrUpdate($"{request.Template}:{request.ToEmail}", 1, (_, prev) => prev + 1);
            return Task.FromResult(new EmailSendResult(true, "resend", $"sim016_{Guid.NewGuid():N}"));
        }
    }
}
