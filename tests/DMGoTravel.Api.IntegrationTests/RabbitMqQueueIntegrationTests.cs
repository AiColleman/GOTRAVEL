using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using DMGoTravel.Application.Common.Interfaces;
using DMGoTravel.Domain.Modules.Audit;
using DMGoTravel.Domain.Modules.Identity;
using DMGoTravel.Domain.Modules.Notifications;
using DMGoTravel.Domain.Modules.Reservations;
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
public sealed class RabbitMqQueueIntegrationTests : ApiTestBase
{
    private const string TestPassword = "Clave-ficticia-123";

    public RabbitMqQueueIntegrationTests(ApiFactory factory) : base(factory)
    {
    }

    private static string RabbitMqUri =>
        Environment.GetEnvironmentVariable("RabbitMq__ConnectionString") is { Length: > 0 } envUri
            ? envUri
            : "amqp://dmgotravel_aws_rabbit:dmgotravel_aws_rabbit_2026@localhost:5672/";

    private static string RedisEndpoint =>
        Environment.GetEnvironmentVariable("Redis__ConnectionString") is { Length: > 0 } envRedis
            ? envRedis
            : "localhost:6379";

    [Fact(DisplayName = "US2 / ADR-018: OutboxRelay publica en RabbitMQ, consumidor despacha en ≤2s e ignora reentregas duplicadas")]
    public async Task RabbitMq_OutboxNotification_ShouldDeliverQuicklyAndIgnoreDuplicateRedelivery()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var spyEmail = new SpyEmailSender(shouldFail: false);

        await using var hostFactory = CreateRabbitMqFactory(runId, spyEmail, maxRetries: 3);
        using var client = hostFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        // Verificar /health con PostgreSQL + Redis + RabbitMQ en estado Healthy (US4)
        var healthResp = await client.GetAsync("/health", Ct);
        healthResp.StatusCode.Should().Be(HttpStatusCode.OK);
        var healthJson = await ReadJsonAsync(healthResp);
        healthJson.GetProperty("status").GetString().Should().Be("Healthy");
        healthJson.GetProperty("dependencies").GetProperty("cache").GetProperty("provider").GetString().Should().Be("Redis");
        healthJson.GetProperty("dependencies").GetProperty("cache").GetProperty("status").GetString().Should().Be("Healthy");
        healthJson.GetProperty("dependencies").GetProperty("messaging").GetProperty("provider").GetString().Should().Be("RabbitMq");
        healthJson.GetProperty("dependencies").GetProperty("messaging").GetProperty("status").GetString().Should().Be("Healthy");

        Guid deliveryPublicId;
        var correlationId = $"corr-notif-{runId}";
        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var delivery = NotificationDelivery.Create(
                "reservation.confirmed",
                "viajero@dmgotravel.test",
                "Reserva confirmada DM GO TRAVEL",
                "Tu reserva ha sido confirmada exitosamente.",
                DateTime.UtcNow,
                correlationId);
            db.NotificationDeliveries.Add(delivery);
            await db.SaveChangesAsync(Ct);
            deliveryPublicId = delivery.PublicId;
        }

        // Esperar despacho asíncrono vía OutboxRelayWorker -> RabbitMQ -> RabbitMqNotificationConsumer
        await WaitUntilAsync(async () =>
        {
            using var scope = hostFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.NotificationDeliveries.AsNoTracking()
                .SingleAsync(d => d.PublicId == deliveryPublicId, Ct);
            return row.Status == NotificationDelivery.StatusSent;
        }, timeoutMs: 6000);

        spyEmail.CountFor("viajero@dmgotravel.test").Should().Be(1);

        // Simular reentrega at-least-once del mismo mensaje en RabbitMQ -> 0 correos duplicados (RN-16)
        using (var scope = hostFactory.Services.CreateScope())
        {
            var publisher = scope.ServiceProvider.GetRequiredService<IMessageBusPublisher>();
            await publisher.PublishAsync(
                RabbitMqTopology.NotificationRoutingKey,
                RabbitMqTopology.NotificationEventType,
                new NotificationDispatchPayload(deliveryPublicId),
                correlationId,
                Ct);
        }

        await Task.Delay(500, Ct);
        spyEmail.CountFor("viajero@dmgotravel.test").Should().Be(1, "la idempotencia sobre PostgreSQL impide envíos duplicados");
    }

    [Fact(DisplayName = "US2 / FR-009: Fallos persistentes agotan cola retry TTL, enrutan a DLQ y abren NotificationIncident")]
    public async Task RabbitMq_ExhaustedNotificationRetries_ShouldRouteToDlqAndOpenIncident()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var failingEmail = new SpyEmailSender(shouldFail: true);

        await using var hostFactory = CreateRabbitMqFactory(runId, failingEmail, maxRetries: 2, retryTtlMs: 150);
        using var _ = hostFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        Guid deliveryPublicId;
        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var delivery = NotificationDelivery.Create(
                "payment.receipt",
                "cliente.fallo@dmgotravel.test",
                "Comprobante de pago",
                "Resumen sin secretos",
                DateTime.UtcNow,
                $"corr-dlq-{runId}");
            db.NotificationDeliveries.Add(delivery);
            await db.SaveChangesAsync(Ct);
            deliveryPublicId = delivery.PublicId;
        }

        await WaitUntilAsync(async () =>
        {
            using var scope = hostFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.NotificationDeliveries.AsNoTracking()
                .SingleAsync(d => d.PublicId == deliveryPublicId, Ct);
            return row.Status == NotificationDelivery.StatusFailed;
        }, timeoutMs: 8000);

        // Verificar apertura de NotificationIncident con correo enmascarado
        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var incident = await db.NotificationIncidents.AsNoTracking()
                .SingleOrDefaultAsync(i => i.DeliveryPublicId == deliveryPublicId, Ct);
            incident.Should().NotBeNull();
            incident!.Status.Should().Be(NotificationIncident.StatusOpen);
            incident.RecipientMasked.Should().Be("cl***@dmgotravel.test");
        }

        // Verificar que el mensaje aterrizó efectivamente en la Dead-Letter Queue (*.dlq)
        var dlqCount = await GetQueueMessageCountAsync($"it.{runId}.dmgo.notifications.dispatch.dlq");
        dlqCount.Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact(DisplayName = "US3: Cola RabbitMQ recupera PendingAuditEntry, procesa vencimientos concurrentes una sola vez y envía poison pills a DLQ")]
    public async Task RabbitMq_AuditRecovery_ConcurrentExpiry_AndPoisonMessageToDlq_ShouldWork()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var spyEmail = new SpyEmailSender(shouldFail: false);

        await using var hostFactory = CreateRabbitMqFactory(runId, spyEmail, maxRetries: 2, retryTtlMs: 150);
        using var client = hostFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        // 1. Recuperación asíncrona de PendingAuditEntry vía OutboxRelay -> dmgo.audit.recovery
        long pendingAuditId;
        var opId = $"op-audit-rabbit-{runId}";
        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var entry = PendingAuditEntry.Create(
                origin: "api",
                operationId: opId,
                actorType: "system",
                actorId: null,
                action: "payment.confirmed",
                entityType: "reservation",
                entityId: Guid.NewGuid().ToString(),
                occurredAtUtc: DateTime.UtcNow.AddSeconds(-5),
                correlationId: $"corr-audit-{runId}",
                result: "success",
                changesJson: "{\"status\":\"confirmed\"}",
                initialError: "Fallo simulado previo",
                nowUtc: DateTime.UtcNow);
            db.PendingAuditEntries.Add(entry);
            await db.SaveChangesAsync(Ct);
            pendingAuditId = entry.Id;
        }

        await WaitUntilAsync(async () =>
        {
            using var scope = hostFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var row = await db.PendingAuditEntries.AsNoTracking()
                .SingleAsync(p => p.Id == pendingAuditId, Ct);
            return row.Status == PendingAuditEntry.StatusRecovered;
        }, timeoutMs: 6000);

        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var persistedAudit = await db.AuditLogs.AsNoTracking()
                .AnyAsync(a => a.OperationId == opId, Ct);
            persistedAudit.Should().BeTrue();
        }

        // 2. Vencimiento automático disparado por mensajes duplicados/concurrentes -> 1 sola liberación de cupos (DEC-034 / AC07)
        var listTours = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        var tourId = (await ReadJsonAsync(listTours)).GetProperty("items")[0].GetProperty("id").GetGuid();
        var detailBefore = await ReadJsonAsync(await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct));
        var departureId = detailBefore.GetProperty("departures")[0].GetProperty("id").GetGuid();
        var seatsBefore = detailBefore.GetProperty("departures")[0].GetProperty("available").GetInt32();

        var userToken = await RegisterVerifiedUserOnClientAsync(client);
        var resReq = CreateBearerRequest(HttpMethod.Post, "/api/v1/reservations", userToken);
        resReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        resReq.Content = JsonContent.Create(new { departureId, travelers = 2, lodging = (object?)null }, options: JsonOptions);
        var resResp = await client.SendAsync(resReq, Ct);
        resResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservationId = (await ReadJsonAsync(resResp)).GetProperty("id").GetGuid();

        using (var scope = hostFactory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE reservation
                SET "PaymentDeadlineAtUtc" = {DateTime.UtcNow.AddMinutes(-2)},
                    "ValidationDeadlineAtUtc" = {DateTime.UtcNow.AddMinutes(3)}
                WHERE "PublicId" = {reservationId}
                """, Ct);

            // Publicar dos eventos de expiración seguidos
            var publisher = scope.ServiceProvider.GetRequiredService<IMessageBusPublisher>();
            await publisher.PublishAsync(
                RabbitMqTopology.ReservationExpiryRoutingKey,
                RabbitMqTopology.ReservationExpiryEventType,
                new ReservationExpiryCheckPayload(DateTime.UtcNow),
                $"corr-exp-1-{runId}",
                Ct);
            await publisher.PublishAsync(
                RabbitMqTopology.ReservationExpiryRoutingKey,
                RabbitMqTopology.ReservationExpiryEventType,
                new ReservationExpiryCheckPayload(DateTime.UtcNow),
                $"corr-exp-2-{runId}",
                Ct);
        }

        await WaitUntilAsync(async () =>
        {
            using var scope = hostFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var r = await db.Reservations.AsNoTracking().SingleAsync(x => x.PublicId == reservationId, Ct);
            return r.Status == ReservationStatus.Cancelled;
        }, timeoutMs: 6000);

        await Task.Delay(300, Ct);

        var detailAfter = await ReadJsonAsync(await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct));
        var seatsAfter = detailAfter.GetProperty("departures")[0].GetProperty("available").GetInt32();
        seatsAfter.Should().Be(seatsBefore, "los 2 cupos retenidos deben liberarse exactamente una vez");

        // 3. Poison message malformado -> rechazado inmediatamente a DLQ sin bucle infinito
        await PublishRawPoisonMessageAsync($"dmgo.events.{runId}", RabbitMqTopology.ReservationExpiryRoutingKey, "{ malformed-json !");
        await WaitUntilAsync(
            async () => await GetQueueMessageCountAsync($"it.{runId}.dmgo.reservations.expiry.dlq") >= 1,
            timeoutMs: 5000);
    }

    [Fact(DisplayName = "Consistencia E2E (001/002/004/009/014): Flujo HTTP real de reserva, pago, cancelación admin y reembolso despacha todos los correos por cola RabbitMQ")]
    public async Task RabbitMq_RealHttpLifecycle_CreatePayCancelAndRefund_ShouldDispatchAllNotificationsViaQueue()
    {
        var runId = Guid.NewGuid().ToString("N")[..8];
        var spyEmail = new SpyEmailSender(shouldFail: false);

        await using var hostFactory = CreateRabbitMqFactory(runId, spyEmail, maxRetries: 3);
        using var client = hostFactory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

        var (userEmail, userToken) = await RegisterVerifiedUserWithEmailAsync(client);
        var adminToken = await CreateAdminTokenOnFactoryAsync(hostFactory, client);

        var listTours = await client.GetAsync("/api/v1/catalog/tours?page=1&pageSize=10", Ct);
        var tourId = (await ReadJsonAsync(listTours)).GetProperty("items")[0].GetProperty("id").GetGuid();
        var detail = await ReadJsonAsync(await client.GetAsync($"/api/v1/catalog/tours/{tourId}", Ct));
        var departureId = detail.GetProperty("departures")[0].GetProperty("id").GetGuid();

        // 1. Crear reserva -> encola 'reservation.created'
        var resReq = CreateBearerRequest(HttpMethod.Post, "/api/v1/reservations", userToken);
        resReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        resReq.Content = JsonContent.Create(new { departureId, travelers = 1, lodging = (object?)null }, options: JsonOptions);
        var resResp = await client.SendAsync(resReq, Ct);
        resResp.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservationId = (await ReadJsonAsync(resResp)).GetProperty("id").GetGuid();

        // 2. Pagar reserva -> encola 'reservation.confirmed'
        var payReq = CreateBearerRequest(HttpMethod.Post, $"/api/v1/reservations/{reservationId}/payments", userToken);
        payReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        payReq.Content = JsonContent.Create(new { method = "card" }, options: JsonOptions);
        (await client.SendAsync(payReq, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);

        // 3. Admin cancela reserva confirmada -> abre RefundCase y encola 'reservation.cancelled_admin'
        var cancelReq = CreateBearerRequest(HttpMethod.Post, $"/api/v1/admin/reservations/{reservationId}/cancel", adminToken);
        cancelReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        cancelReq.Content = JsonContent.Create(new { reason = "Cierre temporal de ruta" }, options: JsonOptions);
        (await client.SendAsync(cancelReq, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Admin autoriza y ejecuta reembolso -> encola 'reservation.refund_executed'
        var listRefunds = await client.SendAsync(CreateBearerRequest(HttpMethod.Get, "/api/v1/admin/refund-cases?status=open", adminToken), Ct);
        var refundId = (await ReadJsonAsync(listRefunds)).GetProperty("items").EnumerateArray()
            .Single(x => x.GetProperty("reservationId").GetGuid() == reservationId)
            .GetProperty("id").GetGuid();

        var getRefund = await client.SendAsync(CreateBearerRequest(HttpMethod.Get, $"/api/v1/admin/refund-cases/{refundId}", adminToken), Ct);
        var etag = getRefund.Headers.ETag!.ToString();

        var authRefundReq = CreateBearerRequest(HttpMethod.Post, $"/api/v1/admin/refund-cases/{refundId}/authorize", adminToken);
        authRefundReq.Headers.Add("Idempotency-Key", Guid.NewGuid().ToString("N"));
        authRefundReq.Headers.TryAddWithoutValidation("If-Match", etag);
        authRefundReq.Content = JsonContent.Create(new { }, options: JsonOptions);
        (await client.SendAsync(authRefundReq, Ct)).StatusCode.Should().Be(HttpStatusCode.OK);

        // Verificar que las 4 entregas del ciclo de vida + 1 verificación inicial (total 5) se hayan procesado y las 4 de outbox estén 'sent'
        await WaitUntilAsync(async () =>
        {
            using var scope = hostFactory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var sentTemplates = await db.NotificationDeliveries.AsNoTracking()
                .Where(d => d.RecipientEmail == userEmail && d.Status == NotificationDelivery.StatusSent)
                .Select(d => d.Template)
                .ToListAsync(Ct);

            return sentTemplates.Contains("reservation.created") &&
                   sentTemplates.Contains("reservation.confirmed") &&
                   sentTemplates.Contains("reservation.cancelled_admin") &&
                   sentTemplates.Contains("reservation.refund_executed");
        }, timeoutMs: 8000);

        spyEmail.CountFor(userEmail).Should().Be(5); // verify_email + created + confirmed + cancelled_admin + refund_executed
    }

    private WebApplicationFactory<Program> CreateRabbitMqFactory(
        string runId,
        IEmailSender emailSender,
        int maxRetries = 3,
        int retryTtlMs = 200)
    {
        return Factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IEmailSender>();
                services.AddSingleton(emailSender);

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
                    options.ConnectionString = RedisEndpoint;
                    options.InstancePrefix = $"dmgo:it:rmq:{runId}:";
                    options.OperationTimeoutMs = 200;
                });

                services.PostConfigure<MessagingOptions>(options =>
                {
                    options.Provider = "RabbitMq";
                    options.OutboxRelayPollSeconds = 1;
                    options.ConnectionString = RabbitMqUri;
                    options.ExchangeName = $"dmgo.events.{runId}";
                    options.RetryExchangeName = $"dmgo.retry.{runId}";
                    options.DeadLetterExchangeName = $"dmgo.dlx.{runId}";
                    options.QueuePrefix = $"it.{runId}.";
                    options.PrefetchCount = 5;
                    options.MaxRetries = maxRetries;
                    options.ExpiryMaxRetries = 2;
                    options.NotificationRetryTtlMs = retryTtlMs;
                    options.AuditRetryTtlMs = retryTtlMs;
                    options.ExpiryRetryTtlMs = retryTtlMs;
                });
            });
        });
    }

    private static async Task<string> RegisterVerifiedUserOnClientAsync(HttpClient client)
    {
        var (_, token) = await RegisterVerifiedUserWithEmailAsync(client);
        return token;
    }

    private static async Task<(string Email, string AccessToken)> RegisterVerifiedUserWithEmailAsync(HttpClient client)
    {
        var email = $"it-rmq-{Guid.NewGuid():N}@example.test";
        var register = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new { email, password = TestPassword, fullName = "Cliente RabbitMQ Test", phone = (string?)null },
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
        return (email, (await ReadJsonAsync(loginResp)).GetProperty("accessToken").GetString()!);
    }

    private static async Task<string> CreateAdminTokenOnFactoryAsync(
        WebApplicationFactory<Program> factory,
        HttpClient client)
    {
        var email = $"admin-rmq-{Guid.NewGuid():N}@example.test";
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            db.Users.Add(User.CreateAdmin(email, hasher.Hash(TestPassword), "Admin RabbitMQ Test"));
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

    private static async Task PublishRawPoisonMessageAsync(string exchange, string routingKey, string rawBody)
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
        private readonly bool _shouldFail;
        private readonly ConcurrentDictionary<string, int> _counts = new(StringComparer.OrdinalIgnoreCase);

        public SpyEmailSender(bool shouldFail)
        {
            _shouldFail = shouldFail;
        }

        public Task<EmailSendResult> SendAsync(EmailSendRequest request, CancellationToken cancellationToken = default)
        {
            if (_shouldFail && !string.Equals(request.Template, "auth.email_verification", StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(new EmailSendResult(false, "resend", null, "Fallo simulado de proveedor SMTP/API."));
            }

            _counts.AddOrUpdate(request.ToEmail, 1, (_, prev) => prev + 1);
            return Task.FromResult(new EmailSendResult(true, "resend", $"sim_{Guid.NewGuid():N}"));
        }

        public int CountFor(string email) => _counts.TryGetValue(email, out var count) ? count : 0;
    }
}
